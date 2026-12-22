using System.Globalization;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.SinkingFunds;

namespace Takamura.Application.Tests.Features.SinkingFunds;

// Catalog §4.5 and the worked examples of UC-035.
public sealed class FundProgressTests
{
    private static readonly FundCycle Seguro = new(1200m, new YearMonth(2027, 1), new YearMonth(2027, 12), Recurrence.Yearly, CycleState.Active);

    [Theory]
    [InlineData(1, 0, 12, 1200, 100)]
    [InlineData(7, 600, 6, 600, 100)]
    [InlineData(8, 650, 5, 550, 110)]
    [InlineData(12, 1090, 1, 110, 110)]
    public void Spreads_what_is_left_over_the_months_left(int month, decimal carriedIn, int monthsLeft, decimal remaining, decimal suggested)
    {
        var fund = FundProgress.Of(Seguro, Envelope(carriedIn, 0m), new YearMonth(2027, month));

        Assert.Equal((monthsLeft, remaining, suggested, (decimal?)100m), (fund.MonthsLeft, fund.Remaining, fund.SuggestedContribution, fund.EvenSplit));
    }

    [Fact]
    public void Twelve_rounded_suggestions_add_up_to_the_target_exactly()
    {
        var navidad = Seguro with { TargetAmount = 800m, Recurrence = Recurrence.None };
        var (saved, suggestions) = (0m, new List<decimal>());
        for (var month = new YearMonth(2027, 1); month <= navidad.Due; month = month.Next())
        {
            var suggested = FundProgress.Of(navidad, Envelope(saved, 0m), month).SuggestedContribution;
            suggestions.Add(suggested);
            saved += suggested;
        }

        Assert.Equal(800m, saved);
        Assert.Equal((8, 4), (suggestions.Count(s => s == 66.67m), suggestions.Count(s => s == 66.66m)));
        Assert.Null(FundProgress.Of(navidad, Envelope(0m, 0m), navidad.Start).EvenSplit);
    }

    [Theory]
    [InlineData(2026, 12, 0, 0, 0, FundStatus.NotStarted)]
    [InlineData(2028, 1, 1200, 0, 0, FundStatus.Overdue)]
    [InlineData(2027, 6, 1100, 100, 0, FundStatus.Funded)]
    [InlineData(2027, 6, 500, 100, 0, FundStatus.OnTrack)]
    [InlineData(2027, 6, 500, 99.99, 0, FundStatus.Behind)]
    [InlineData(2027, 6, 1100, 100, 1, FundStatus.OnTrack)]
    public void Takes_the_first_status_that_applies(int year, int month, decimal carriedIn, decimal assigned, decimal spent, FundStatus status) =>
        Assert.Equal(status, FundProgress.Of(Seguro, Envelope(carriedIn, assigned, spent), new YearMonth(year, month)).Status);

    [Fact]
    public void Suggests_nothing_before_the_start_and_one_month_once_overdue()
    {
        Assert.Equal(0m, FundProgress.Of(Seguro, Envelope(0m, 0m), new YearMonth(2026, 11)).SuggestedContribution);
        var overdue = FundProgress.Of(Seguro, Envelope(1000m, 0m), new YearMonth(2028, 2));
        Assert.Equal((1, 200m), (overdue.MonthsLeft, overdue.SuggestedContribution));
        Assert.Equal(FundStatus.Funded, FundProgress.Of(Seguro with { State = CycleState.Closed }, Envelope(1200m, 0m), new YearMonth(2028, 2)).Status);
    }

    [Theory]
    [InlineData(300, "25.0")]
    [InlineData(1350, "112.5")]
    [InlineData(1, "0.1")]
    [InlineData(-60, "-5.0")]
    public void Shows_how_full_the_fund_is_to_one_decimal_without_a_cap(decimal available, string percent) =>
        Assert.Equal(decimal.Parse(percent, CultureInfo.InvariantCulture), FundProgress.Of(Seguro, Envelope(available, 0m), new YearMonth(2027, 3)).Percent);

    private static EnvelopeMonth Envelope(decimal carriedIn, decimal assigned, decimal spent = 0m) =>
        new(carriedIn, assigned, spent, carriedIn + assigned - spent, null);
}
