using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Features.Users.ChangeMe;
using Takamura.Application.Features.Users.RetrieveMe;

namespace Takamura.Application.Tests.Features.Users.ChangeMe;

// UC-002: PATCH api/me { displayName? } with If-Match. A field left out is not changed; one sent as null is an error.
[Collection(SqlServerTests.Name)]
public sealed class ChangeMeServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Sets_the_trimmed_display_name_with_the_version_read()
    {
        var me = await TestUsers.Create(sql);
        var before = await Version(me);

        var changed = (await Change(me, new(true, "  Rey Rodríguez ", before))).Value;

        Assert.Equal("Rey Rodríguez", changed.DisplayName);
        Assert.NotEqual(before, changed.RowVersion);
        Assert.Equal("Rey Rodríguez", (await TestUsers.Read(sql, me)).DisplayName);
    }

    [Fact]
    public async Task Leaves_a_field_that_was_not_sent_as_it_is()
    {
        var me = await TestUsers.Create(sql, "Ana");
        var before = await Version(me);

        var same = (await Change(me, new(false, null, before))).Value;

        Assert.Equal(("Ana", before), (same.DisplayName, same.RowVersion));
    }

    [Theory]
    [InlineData(null, "Display name is required")]
    [InlineData("   ", "Display name is required")]
    [InlineData("x", "Display name must be at most 100 characters")]
    public async Task Rejects_a_display_name_that_is_missing_or_too_long(string? displayName, string error)
    {
        var me = await TestUsers.Create(sql);
        var sent = displayName == "x" ? new string('x', 101) : displayName;

        Assert.Equal(error, Assert.Single((await Change(me, new(true, sent, await Version(me)))).Errors).Message);
    }

    [Fact]
    public async Task Changing_names_the_version_read()
    {
        var me = await TestUsers.Create(sql);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Change(me, new(true, "Rey", null))).Errors));
        Assert.Equal("Profile was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Change(me, new(true, "Rey", "1"))).Errors)).Message);
    }

    private async Task<string> Version(int userId) => await TestMoney.Version<User>(sql, userId);

    private async Task<Result<RetrieveMeOutput>> Change(int userId, ChangeMeInput input)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        return await new ChangeMeService(db, TestUsers.SignedIn(userId)).Handle(input, CancellationToken.None);
    }
}
