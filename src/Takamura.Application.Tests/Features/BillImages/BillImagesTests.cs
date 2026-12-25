using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.BillImages;
using Takamura.Application.Features.BillImages.Clean;
using Takamura.Application.Features.BillImages.Create;
using Takamura.Application.Features.BillImages.Delete;
using Takamura.Application.Features.BillImages.Retrieve;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.Bills.Delete;
using Takamura.Application.Features.Bills.Retrieve;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.BillImages;

// UC-045: up to 2 images on a bill, their files in Blob Storage (DEC-026).
[Collection(SqlServerTests.Name)]
public sealed class BillImagesTests(SqlServerFixture sql, AzuriteFixture azurite)
{
    private readonly BillImageStore _store = azurite.NewStore();

    public static TheoryData<byte[], string> Kinds => new()
    {
        { TestImages.Jpeg, "image/jpeg" },
        { TestImages.Png, "image/png" },
        { TestImages.WebP, "image/webp" },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task An_image_is_kept_and_read_back_with_the_type_its_bytes_say(byte[] content, string contentType)
    {
        var plan = await Plan();

        var added = (await Add(plan, content)).Value;
        var file = (await Read(plan, added.Id)).Value;

        Assert.Equal((1, contentType, content.Length), (added.Position, added.ContentType, added.Size));
        Assert.Equal(contentType, file.ContentType);
        Assert.Equal(content, file.Content);
        Assert.Equal([added], await Listed(plan));
    }

    [Fact]
    public async Task A_bill_has_at_most_2_images_and_a_removed_one_frees_its_place()
    {
        var plan = await Plan();
        var first = (await Add(plan, TestImages.Jpeg)).Value;
        var second = (await Add(plan, TestImages.Png)).Value;

        var third = await Add(plan, TestImages.WebP);
        var removed = await Remove(plan, first.Id, first.RowVersion);
        var gone = await Read(plan, first.Id);
        var replacement = (await Add(plan, TestImages.WebP)).Value;

        Assert.Equal("A bill can have at most 2 images", Assert.Single(third.Errors).Message);
        Assert.True(removed.IsSuccess);
        Missing(gone);
        Assert.Equal(1, replacement.Position);
        Assert.Equal([replacement, second], await Listed(plan));
    }

    [Fact]
    public async Task Uploads_at_once_never_pass_the_limit()
    {
        var plan = await Plan();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Add(plan, TestImages.Jpeg)));

        Assert.Equal(2, results.Count(r => r.IsSuccess));
        Assert.Equal([1, 2], (await Listed(plan)).Select(i => i.Position));
    }

    [Fact]
    public async Task Only_a_jpeg_png_or_webp_of_up_to_5_MB_is_taken()
    {
        var plan = await Plan();
        const int limit = 5 * 1024 * 1024;

        Assert.Equal("Image is required", Error(await Add(plan, null)));
        Assert.Equal("Image is required", Error(await Add(plan, [])));
        foreach (var other in new[] { "<svg>"u8.ToArray(), [0xFF, 0xD8], TestImages.WebP[..8], [.. "RIFF"u8, 9, 9, 9, 9, .. "WAVE"u8], [.. "XXXX"u8, 9, 9, 9, 9, .. "WEBP"u8] })
        {
            Assert.Equal("Image must be a JPEG, PNG or WebP", Error(await Add(plan, other)));
        }

        Assert.Equal("Image must be at most 5 MB", Assert.IsType<TooLargeError>(Assert.Single((await Add(plan, TestImages.JpegOf(limit + 1))).Errors)).Message);
        Assert.Equal(limit, (await Add(plan, TestImages.JpegOf(limit))).Value.Size);
    }

    [Fact]
    public async Task Members_see_images_and_only_editors_and_owners_change_them()
    {
        var plan = await Plan();
        var image = (await Add(plan, TestImages.Jpeg)).Value;
        var editor = plan with { Me = await TestBudgets.Member(sql, plan.Budget, BudgetRole.Editor) };
        var viewer = plan with { Me = await TestBudgets.Member(sql, plan.Budget, BudgetRole.Viewer) };
        var stranger = plan with { Me = await TestUsers.Create(sql) };

        Assert.True((await Add(editor, TestImages.Png)).IsSuccess);
        Assert.True((await Read(viewer, image.Id)).IsSuccess);
        Assert.IsType<ForbiddenError>(Assert.Single((await Add(viewer, TestImages.Jpeg)).Errors));
        Assert.IsType<ForbiddenError>(Assert.Single((await Remove(viewer, image.Id, image.RowVersion)).Errors));
        Assert.Equal("Bill does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Add(stranger, TestImages.Jpeg)).Errors)).Message);
        Missing(await Read(stranger, image.Id));
        Missing(await Remove(stranger, image.Id, image.RowVersion));
    }

    [Fact]
    public async Task An_archived_budget_keeps_its_images_as_they_are()
    {
        var plan = await Plan();
        var image = (await Add(plan, TestImages.Jpeg)).Value;
        await TestBudgets.Archive(sql, plan.Budget);

        Assert.Equal("Budget is archived", Error(await Add(plan, TestImages.Jpeg)));
        Assert.Equal("Budget is archived", Assert.Single((await Remove(plan, image.Id, image.RowVersion)).Errors).Message);
        Assert.True((await Read(plan, image.Id)).IsSuccess);
    }

    [Fact]
    public async Task Removing_needs_the_version_read()
    {
        var plan = await Plan();
        var image = (await Add(plan, TestImages.Jpeg)).Value;

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Remove(plan, image.Id, null)).Errors));
        Assert.Equal("Image was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Remove(plan, image.Id, "1")).Errors)).Message);
        Assert.Single(await Listed(plan));
    }

    [Fact]
    public async Task Correcting_a_bill_keeps_its_images_and_deleting_it_stops_serving_them()
    {
        var plan = await Plan();
        var image = (await Add(plan, TestImages.Jpeg)).Value;

        var corrected = (await Run(sql, plan.Me, (db, access, balances) => new ChangeBillService(db, access, balances, Today).Handle(
            new ChangeBillInput(plan.Bill, new(new DateOnly(2027, 2, 2), "Pali", "Compras", null, [new(plan.Luz, 3m, null, null)]), plan.Version), CancellationToken.None))).Value;
        var kept = await Listed(plan);
        await DeleteBill(plan, corrected.RowVersion);

        Assert.Equal([image], kept);
        Missing(await Read(plan, image.Id));
        Assert.Equal("Bill does not exist", Error(await Add(plan, TestImages.Jpeg)));
    }

    [Fact]
    public async Task The_history_says_when_an_image_was_added()
    {
        var plan = await Plan();
        var image = (await Add(plan, TestImages.Jpeg)).Value;

        await using var db = sql.CreateContext(TestUsers.SignedIn(plan.Me));
        var entry = await db.AuditEntries.SingleAsync(e => e.Entity == "BillImage" && e.EntityId == image.Id);

        Assert.Equal((plan.Budget, plan.Me), (entry.BudgetId, entry.UserId));
    }

    // DEC-026: files without a row after a day, and those of images and bills deleted more than 30 days ago.
    [Fact]
    public async Task The_cleanup_deletes_only_the_files_nobody_can_need()
    {
        var plan = await Plan();
        var kept = await Key((await Add(plan, TestImages.Jpeg)).Value);
        var removedImage = (await Add(plan, TestImages.Png)).Value;
        var removed = await Key(removedImage);
        await Remove(plan, removedImage.Id, removedImage.RowVersion);
        var other = await Plan();
        var ofDeletedBill = await Key((await Add(other, TestImages.WebP)).Value);
        await DeleteBill(other, other.Version);
        await _store.Save("orphan", TestImages.Jpeg, CancellationToken.None);

        Assert.Equal(0, await Clean(TimeSpan.FromHours(23)));
        Assert.Equal(1, await Clean(TimeSpan.FromHours(25)));
        Assert.Equal(Sorted(kept, removed, ofDeletedBill), await Files());
        Assert.Equal(0, await Clean(TimeSpan.FromDays(29)));
        Assert.Equal(2, await Clean(TimeSpan.FromDays(31)));
        Assert.Equal([kept], await Files());
        Assert.Equal(0, await Clean(TimeSpan.FromDays(31)));
    }

    [Fact]
    public async Task The_cleanup_has_nothing_to_do_before_the_first_image() => Assert.Equal(0, await Clean(TimeSpan.FromDays(31)));

    private static string Error<T>(Result<T> result) => Assert.Single(result.Errors).Message;

    private static void Missing(ResultBase result) =>
        Assert.Equal("Image does not exist", Assert.IsType<NotFoundError>(Assert.Single(result.Errors)).Message);

    private static string[] Sorted(params string[] keys) => [.. keys.Order(StringComparer.Ordinal)];

    private Task<Result<BillImageSummary>> Add(Arranged plan, byte[]? content) =>
        Run(sql, plan.Me, (db, access, _) => new CreateBillImageService(db, access, _store).Handle(new CreateBillImageInput(plan.Bill, content), CancellationToken.None));

    private Task<Result<BillImageFile>> Read(Arranged plan, int image) =>
        Run(sql, plan.Me, (db, _, _) => new RetrieveBillImageService(db, _store).Handle(new RetrieveBillImageInput(image), CancellationToken.None));

    private Task<Result> Remove(Arranged plan, int image, string? version) =>
        Run(sql, plan.Me, (db, access, _) => new DeleteBillImageService(db, access).Handle(new DeleteBillImageInput(image, version), CancellationToken.None));

    private async Task DeleteBill(Arranged plan, string version) => Assert.True(
        (await Run(sql, plan.Me, (db, access, _) => new DeleteBillService(db, access).Handle(new DeleteBillInput(plan.Bill, version), CancellationToken.None))).IsSuccess);

    private async Task<IReadOnlyList<BillImageSummary>> Listed(Arranged plan) =>
        (await Run(sql, plan.Me, (db, _, _) => new RetrieveBillService(db).Handle(new RetrieveBillInput(plan.Bill), CancellationToken.None))).Value.Images;

    // Nobody is signed in when the cleanup runs.
    private async Task<int> Clean(TimeSpan later)
    {
        await using var db = sql.CreateContext(new());
        return await new CleanBillImagesService(db, _store, new TestTime(DateTimeOffset.UtcNow + later)).Handle(CancellationToken.None);
    }

    private async Task<string> Key(BillImageSummary image)
    {
        await using var db = sql.CreateContext(new());
        return await db.BillImages.IgnoreQueryFilters().Where(i => i.Id == image.Id).Select(i => i.BlobKey).SingleAsync();
    }

    private async Task<string[]> Files() => Sorted([.. await _store.StoredBefore(DateTimeOffset.MaxValue, CancellationToken.None)]);

    private async Task<Arranged> Plan()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));
        var bill = await TestMoney.Bill(sql, me, budget, "2027-02-01", (subs[0], 5m));
        return new Arranged(me, budget, subs[0], bill, await TestMoney.Version<Bill>(sql, bill));
    }

    private sealed record Arranged(int Me, int Budget, int Luz, int Bill, string Version);
}
