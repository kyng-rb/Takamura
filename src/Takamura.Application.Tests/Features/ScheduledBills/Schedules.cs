using FluentResults;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.ScheduledBills;
using Takamura.Application.Features.ScheduledBills.Change;
using Takamura.Application.Features.ScheduledBills.Create;
using Takamura.Application.Features.ScheduledBills.Delete;
using Takamura.Application.Features.ScheduledBills.List;
using Takamura.Application.Features.ScheduledBills.Retrieve;
using Takamura.Application.Features.ScheduledBills.Run;
using Takamura.Application.Features.Users;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.ScheduledBills;

/// <summary>A budget with Luz and Internet, and the UC-030 actions called the way the API calls them, on any day.</summary>
internal sealed record Schedules(SqlServerFixture Sql, int Me, int Budget, int Luz, int Internet)
{
    public static async Task<Schedules> Arrange(SqlServerFixture sql)
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Hogar", 1, ("Luz", SubCategoryType.Regular), ("Internet", SubCategoryType.Regular));
        return new Schedules(sql, me, budget, subs[0], subs[1]);
    }

    public ScheduledBillBody Claro(int day = 10, string start = "2027-01-01", string? end = null, string? currency = null, string frequency = "Monthly") => new(
        "Claro", "Internet y teléfono", currency, [new BillLineInput(Internet, 30m, "Fibra", null), new BillLineInput(Luz, 12.5m, null, 2m)],
        frequency, day, TestMoney.Day(start), end is null ? null : TestMoney.Day(end));

    public Task<Result<ScheduledBillItem>> Create(ScheduledBillBody body, string today = "2027-01-05", int? userId = null) =>
        Run(Sql, userId ?? Me, (db, access, _) => new CreateScheduledBillService(db, access, TestUsers.SignedIn(userId ?? Me), At(today)).Handle(new CreateScheduledBillInput(Budget, body), CancellationToken.None));

    public async Task<ScheduledBillItem> Created(ScheduledBillBody body, string today = "2027-01-05", int? userId = null) => (await Create(body, today, userId)).Value;

    public Task<Result<ScheduledBillItem>> Change(int id, ScheduledBillBody body, string? ifMatch, string today = "2027-01-05", int? userId = null) =>
        Run(Sql, userId ?? Me, (db, access, _) => new ChangeScheduledBillService(db, access, At(today)).Handle(new ChangeScheduledBillInput(id, body, ifMatch), CancellationToken.None));

    public Task<Result> Delete(int id, string? ifMatch) =>
        Run(Sql, Me, (db, access, _) => new DeleteScheduledBillService(db, access).Handle(new DeleteScheduledBillInput(id, ifMatch), CancellationToken.None));

    public Task<Result<ScheduledBillItem>> Retrieve(int id, int? userId = null) =>
        Run(Sql, userId ?? Me, (db, _, _) => new RetrieveScheduledBillService(db).Handle(new RetrieveScheduledBillInput(id), CancellationToken.None));

    public Task<Result<IReadOnlyList<ScheduledBillItem>>> List(int? userId = null) =>
        Run(Sql, userId ?? Me, (db, access, _) => new ListScheduledBillsService(db, access).Handle(new ListScheduledBillsInput(Budget), CancellationToken.None));

    /// <summary>The background run (UC-030 run): services as the API registers them, today as given.</summary>
    public async Task<int> RunDue(string today)
    {
        var services = new ServiceCollection();
        services.AddScoped<CurrentUser>();
        services.AddScoped(provider => Sql.CreateContext(provider.GetRequiredService<CurrentUser>()));
        services.AddScoped<ScheduledBillRun>();
        await using var provider = services.BuildServiceProvider();
        return await new ScheduledBillRunner(provider.GetRequiredService<IServiceScopeFactory>(), At(today)).RunDue(CancellationToken.None);
    }

    /// <summary>The bills a schedule created, by date: (date, merchant, created by, original total).</summary>
    public async Task<List<(DateOnly Date, string Merchant, int? CreatedBy, decimal Total)>> Bills(int scheduleId)
    {
        await using var db = Sql.CreateContext(TestUsers.SignedIn(Me));
        return [.. db.Bills.Where(b => b.ScheduledBillId == scheduleId).OrderBy(b => b.Date)
            .Select(b => new { b.Date, b.Merchant, b.CreatedByUserId, Total = b.Lines.Sum(l => l.OriginalAmount) }).AsEnumerable()
            .Select(b => (b.Date, b.Merchant, b.CreatedByUserId, b.Total))];
    }

    public static ScheduledBillBody Empty => new(null, null, null, null, null, null, null, null);

    // Noon in GMT-6 on the given day.
    private static TestTime At(string day) => TestTime.At($"{day}T18:00:00Z");
}
