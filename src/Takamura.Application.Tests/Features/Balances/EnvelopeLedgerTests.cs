using Takamura.Application.Common;
using Takamura.Application.Features.Balances;

namespace Takamura.Application.Tests.Features.Balances;

// Catalog §4.2: Available(s, m) = CarriedIn + Assigned − Spent, carried from month to month (README Rule 3).
public sealed class EnvelopeLedgerTests
{
    private const int Comida = 1;
    private const int Luz = 2;
    private static readonly YearMonth Jan = new(2027, 1);
    private static readonly YearMonth Feb = new(2027, 2);
    private static readonly YearMonth Mar = new(2027, 3);
    private static readonly YearMonth Apr = new(2027, 4);

    [Fact]
    public void Carries_what_is_left_into_the_next_month()
    {
        var ledger = EnvelopeLedger.Empty
            .WithAssigned(Comida, Jan, 300).WithSpent(Comida, Jan, 250)
            .WithAssigned(Comida, Feb, 300).WithSpent(Comida, Feb, 100).WithSpent(Comida, Feb, 20);

        Assert.Equal(new EnvelopeMonth(0, 300, 250, 50, null), ledger.Month(Comida, Jan));
        Assert.Equal(new EnvelopeMonth(50, 300, 120, 230, null), ledger.Month(Comida, Feb));
        Assert.Equal(new EnvelopeMonth(230, 0, 0, 230, null), ledger.Month(Comida, Mar));
    }

    [Fact]
    public void Overspending_stays_in_the_envelope_and_says_since_when()
    {
        var ledger = EnvelopeLedger.Empty
            .WithAssigned(Luz, Jan, 50).WithSpent(Luz, Jan, 80)
            .WithSpent(Luz, Feb, 5)
            .WithAssigned(Luz, Mar, 100);

        Assert.Equal(new EnvelopeMonth(0, 50, 80, -30, Jan), ledger.Month(Luz, Jan));
        Assert.Equal(new EnvelopeMonth(-30, 0, 5, -35, Jan), ledger.Month(Luz, Feb));
        Assert.True(ledger.Month(Luz, Feb).Overspent);
        Assert.Equal(new EnvelopeMonth(-35, 100, 0, 65, null), ledger.Month(Luz, Mar));
        Assert.False(ledger.Month(Luz, Mar).Overspent);
    }

    [Fact]
    public void A_new_run_of_overspending_starts_after_a_covered_month()
    {
        var ledger = EnvelopeLedger.Empty
            .WithSpent(Luz, Jan, 10).WithAssigned(Luz, Feb, 10).WithSpent(Luz, Mar, 1);

        Assert.Equal(Jan, ledger.Month(Luz, Jan).OverspentSince);
        Assert.Null(ledger.Month(Luz, Feb).OverspentSince);
        Assert.Equal(Mar, ledger.Month(Luz, Apr).OverspentSince);
    }

    [Fact]
    public void Replacing_an_assignment_and_unknown_envelopes()
    {
        var ledger = EnvelopeLedger.Empty.WithAssigned(Comida, Jan, 300).WithAssigned(Comida, Jan, 120);

        Assert.Equal(120, ledger.Month(Comida, Jan).Available);
        Assert.Equal(new EnvelopeMonth(0, 0, 0, 0, null), ledger.Month(Luz, Jan));
        Assert.Equal([Comida], ledger.SubCategories);
    }
}
