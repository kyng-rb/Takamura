using System.Globalization;
using FluentResults;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.ExchangeRates.Delete;
using Takamura.Application.Features.ExchangeRates.List;
using Takamura.Application.Features.ExchangeRates.Resolve;
using Takamura.Application.Features.ExchangeRates.Record;
using Takamura.Application.Features.Users;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.ExchangeRates;

// UC-007: PUT / DELETE api/exchange-rates/{date}, admins only. UC-008: GET api/exchange-rates and api/exchange-rates/{date}.
[Collection(SqlServerTests.Name)]
public sealed class ExchangeRatesServiceTests(SqlServerFixture sql) : IAsyncLifetime
{
    // Bills in córdobas are counted in every budget (UC-007) and bills outlive each test: each test writes in a year of its own,
    // with a rate at a fence so the count stops before later years.
    private const string Fence = "2001-12-01";

    private int _admin;

    public async Task InitializeAsync()
    {
        await TestRates.Clear(sql);
        _admin = await TestUsers.Create(sql, "Admin");
    }

    public async Task DisposeAsync() => await TestRates.Clear(sql);

    [Fact]
    public async Task An_admin_records_a_rate_and_replaces_it_with_the_version_read()
    {
        await TestRates.Add(sql, "2003-12-01", 36m);
        var created = (await Set(_admin, new(Day("2003-06-15"), 36.6243m, null))).Value;
        var replaced = (await Set(_admin, new(Day("2003-06-15"), 36.7m, created.Rate.RowVersion))).Value;

        Assert.True(created.Created);
        Assert.Equal((Day("2003-06-15"), 36.6243m), (created.Rate.Date, created.Rate.Rate));
        Assert.Empty(created.Rate.Warnings);
        Assert.False(replaced.Created);
        Assert.Equal(36.7m, replaced.Rate.Rate);
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Set(_admin, new(Day("2003-06-15"), 37m, null))).Errors));
        Assert.IsType<PreconditionFailedError>(Assert.Single((await Set(_admin, new(Day("2003-06-15"), 37m, created.Rate.RowVersion))).Errors));
    }

    [Fact]
    public async Task Only_an_admin_writes_rates_and_every_bad_value_is_reported_together()
    {
        var someone = await TestUsers.Create(sql);

        var future = await Set(_admin, new(Day("2029-01-01"), 0m, null));
        var precise = await Set(_admin, new(Day("1999-12-31"), 36.12345m, null));
        var missing = await Set(_admin, new(Day("2027-01-15"), null, null));

        Assert.Equal(["Date must not be after 2028-12-31", "Rate must be greater than 0"], future.Errors.Select(e => e.Message));
        Assert.Equal(["Date must be between 2000 and 2100", "Rate can have at most 4 decimal places"], precise.Errors.Select(e => e.Message));
        Assert.Equal("Rate is required", Assert.Single(missing.Errors).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await Set(someone, new(Day("2027-01-15"), 36.6m, null))).Errors));
        Assert.IsType<ForbiddenError>(Assert.Single((await Delete(someone, new(Day("2027-01-15"), "1"))).Errors));
    }

    // The central bank announces the rate of the whole next year.
    [Fact]
    public async Task An_announced_rate_is_recorded_ahead_and_waits_for_its_day()
    {
        await TestRates.Add(sql, "2027-02-01", 36.62m);

        var announced = await Set(_admin, new(Day("2028-12-31"), 36.7m, null));

        Assert.True(announced.Value.Created);
        Assert.Equal(36.62m, (await Resolve(_admin, Day("2028-12-30"))).Value.Rate);
        Assert.Equal(36.7m, (await Resolve(_admin, Day("2028-12-31"))).Value.Rate);
    }

    [Fact]
    public async Task Warns_when_a_rate_jumps_and_says_how_many_bills_in_cordobas_it_converts()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestRates.Add(sql, "2001-01-01", 36.62m);
        await TestRates.Add(sql, Fence, 36m);
        await TestMoney.Bill(sql, me, budget, "2001-01-10", "Pali", Currency.NIO, (await Envelope(me, budget), 500m));
        await TestMoney.Bill(sql, me, budget, "2001-01-20", "Pali", Currency.NIO, (await Envelope(me, budget), 300m));
        await TestMoney.Bill(sql, me, budget, "2001-01-21", "La Colonia", Currency.USD, (await Envelope(me, budget), 10m));

        var jump = (await Set(_admin, new(Day("2001-01-15"), 3.6624m, null))).Value.Rate.Warnings;
        var later = (await Set(_admin, new(Day("2001-02-01"), 36.7m, null))).Value.Rate.Warnings;

        Assert.Equal(["Rate 3.6624 differs by more than 10% from 36.6200 on 2001-01-01", "1 bill in córdobas now uses this rate"], jump);
        Assert.Equal(["Rate 36.7000 differs by more than 10% from 3.6624 on 2001-01-15"], later);
    }

    [Fact]
    public async Task Deleting_a_rate_needs_its_version_and_warns_about_bills_left_with_no_rate()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestRates.Add(sql, "2002-01-01", 36.62m);
        await TestRates.Add(sql, "2002-02-01", 36.7m);
        await TestRates.Add(sql, "2002-12-01", 36m);
        await TestMoney.Bill(sql, me, budget, "2002-01-10", "Pali", Currency.NIO, (await Envelope(me, budget), 500m));
        await TestMoney.Bill(sql, me, budget, "2002-02-20", "Pali", Currency.NIO, (await Envelope(me, budget), 300m));

        var later = await Delete(_admin, new(Day("2002-02-01"), await Version("2002-02-01")));
        var first = await Delete(_admin, new(Day("2002-01-01"), await Version("2002-01-01")));

        Assert.Empty(later.Value);
        Assert.Equal(["2 bills in córdobas now have no rate"], first.Value);
        Assert.Equal("Exchange rate does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Delete(_admin, new(Day("2002-01-01"), "1"))).Errors)).Message);
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Delete(_admin, new(Day("2002-12-01"), null))).Errors));
    }

    [Fact]
    public async Task Anyone_lists_rates_newest_first_and_resolves_the_rate_in_force_on_a_date()
    {
        var someone = await TestUsers.Create(sql);
        await TestRates.Add(sql, "2027-01-01", 36.62m);
        await TestRates.Add(sql, "2027-01-15", 36.65m);
        await TestRates.Add(sql, "2027-02-01", 36.7m);

        var all = (await List(someone, new())).Value;
        var january = (await List(someone, new(Day("2027-01-01"), Day("2027-01-31"), Page: 2, PageSize: 1))).Value;
        var exact = (await Resolve(someone, Day("2027-01-15"))).Value;
        var stale = (await Resolve(someone, Day("2027-03-05"))).Value;

        Assert.Equal([Day("2027-02-01"), Day("2027-01-15"), Day("2027-01-01")], all.Items.Select(r => r.Date));
        Assert.Equal((2, Day("2027-01-01")), (january.TotalCount, Assert.Single(january.Items).Date));
        Assert.Equal((Day("2027-01-15"), 36.65m, false), (exact.RateDate, exact.Rate, exact.Stale));
        Assert.NotNull(exact.RowVersion);
        Assert.Equal((Day("2027-03-05"), Day("2027-02-01"), true), (stale.RequestedDate, stale.RateDate, stale.Stale));
        Assert.Null(stale.RowVersion);
        Assert.Equal(
            "Exchange rate on or before 2026-12-31 does not exist",
            Assert.IsType<NotFoundError>(Assert.Single((await Resolve(someone, Day("2026-12-31"))).Errors)).Message);
        Assert.Equal("Date must be between 2000 and 2100", Assert.Single((await Resolve(someone, Day("2101-01-01"))).Errors).Message);
        Assert.Equal(["From must be less than or equal to To", "Page size must be between 1 and 200"], (await List(someone, new(Day("2027-02-01"), Day("2027-01-01"), PageSize: 0))).Errors.Select(e => e.Message));
    }

    private static DateOnly Day(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture);

    private async Task<int> Envelope(int me, int budget) =>
        (await TestCategories.Create(sql, me, budget, $"Comida {Guid.NewGuid():N}"[..20], 1, ("Super", Application.Features.Categories.SubCategoryType.Regular))).SubCategories[0];

    private async Task<string> Version(string date) => (await Resolve(_admin, Day(date))).Value.RowVersion!;

    private IOptions<UsersOptions> Admins()
    {
        var options = new UsersOptions();
        options.AdminEmails.Add(TestUsers.Read(sql, _admin).GetAwaiter().GetResult().Email.ToUpperInvariant());
        return Options.Create(options);
    }

    private async Task<Result<SavedExchangeRate>> Set(int userId, RecordExchangeRateInput input)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        return await new RecordExchangeRateService(db, TestUsers.SignedIn(userId), Admins(), Today).Handle(input, CancellationToken.None);
    }

    private async Task<Result<IReadOnlyList<string>>> Delete(int userId, DeleteExchangeRateInput input)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        return await new DeleteExchangeRateService(db, TestUsers.SignedIn(userId), Admins()).Handle(input, CancellationToken.None);
    }

    private async Task<Result<ExchangeRateList>> List(int userId, ListExchangeRatesInput input)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        return await new ListExchangeRatesService(db).Handle(input, CancellationToken.None);
    }

    private async Task<Result<ResolvedExchangeRate>> Resolve(int userId, DateOnly date)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        return await new ResolveExchangeRateService(db).Handle(new ResolveExchangeRateInput(date), CancellationToken.None);
    }
}
