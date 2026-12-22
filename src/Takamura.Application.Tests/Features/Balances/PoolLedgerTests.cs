using Takamura.Application.Common;
using Takamura.Application.Features.Balances;

namespace Takamura.Application.Tests.Features.Balances;

// Catalog §4.3: Pool(m) = Pool(m − 1) + PoolIn(m) − PoolOut(m) − MonthBudget(m), never negative (C14).
public sealed class PoolLedgerTests
{
    private static readonly YearMonth Jan = new(2027, 1);
    private static readonly YearMonth Feb = new(2027, 2);
    private static readonly YearMonth Mar = new(2027, 3);

    [Fact]
    public void Follows_the_catalog_example()
    {
        // 600 carried in; a payment of +1,000 and a +100 repayment arrive, a −200 loan leaves; February takes 1,200.
        var ledger = PoolLedger.Empty
            .WithEntry(Jan, 600)
            .WithEntry(Feb, 1000).WithEntry(Feb, 100).WithEntry(Feb, -200)
            .WithMonthBudget(Feb, 1200);

        Assert.Equal(new PoolStatement(600, 1100, 200, 1200, 300), ledger.Statement(Feb));
    }

    [Fact]
    public void Months_before_the_first_are_zero_and_months_after_the_last_carry_the_pool()
    {
        var ledger = PoolLedger.Empty.WithEntry(Feb, 500).WithMonthBudget(Feb, 200);

        Assert.Equal(new PoolStatement(0, 0, 0, 0, 0), ledger.Statement(Jan));
        Assert.Equal(new PoolStatement(300, 0, 0, 0, 300), ledger.Statement(new YearMonth(2028, 6)));
    }

    [Fact]
    public void A_month_can_take_only_what_no_later_month_needs()
    {
        // 1,000 in January; March already takes 700, so January can take at most 300 more.
        var ledger = PoolLedger.Empty.WithEntry(Jan, 1000).WithMonthBudget(Mar, 700);

        Assert.Equal(300, ledger.CanRaiseBy(Jan));
        Assert.Equal(300, ledger.CanRaiseBy(Mar));
        Assert.Equal(300, ledger.CanRaiseBy(new YearMonth(2027, 9)));
    }

    [Fact]
    public void Reports_the_first_month_whose_pool_goes_negative()
    {
        var ledger = PoolLedger.Empty.WithEntry(Jan, 1000).WithMonthBudget(Feb, 1050).WithEntry(Mar, -10);

        Assert.Equal("Pool for 2027-02 would be -$50.00", Assert.Single(ledger.EnsureNeverNegative().Errors).Message);
        Assert.True(ledger.WithMonthBudget(Feb, 990).EnsureNeverNegative().IsSuccess);
    }

    [Fact]
    public void Removing_an_entry_or_a_month_budget_takes_it_out_of_its_side()
    {
        var ledger = PoolLedger.Empty.WithEntry(Jan, 300).WithEntry(Jan, -100).WithMonthBudget(Jan, 50)
            .WithoutEntry(Jan, 300).WithoutEntry(Jan, -100).WithMonthBudget(Jan, 0);

        Assert.Equal(new PoolStatement(0, 0, 0, 0, 0), ledger.Statement(Jan));
    }
}
