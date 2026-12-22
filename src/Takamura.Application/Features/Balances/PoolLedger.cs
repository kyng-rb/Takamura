using System.Collections.Immutable;
using FluentResults;
using Takamura.Application.Common;

namespace Takamura.Application.Features.Balances;

/// <summary>The pool as it stands in one month (catalog §4.3, UC-022).</summary>
public sealed record PoolStatement(decimal CarriedIn, decimal In, decimal Out, decimal MonthBudget, decimal Balance);

/// <summary>
/// The pool of one budget (catalog §4.3, DEC-012, DEC-020): money in and out by month, and what each month budget takes.
/// Pure and immutable: a write builds the ledger it would leave and checks it before saving (C14).
/// </summary>
public sealed class PoolLedger
{
    private readonly ImmutableSortedDictionary<YearMonth, Flow> _months;

    private PoolLedger(ImmutableSortedDictionary<YearMonth, Flow> months) => _months = months;

    public static PoolLedger Empty { get; } = new(ImmutableSortedDictionary<YearMonth, Flow>.Empty);

    /// <summary>A pool entry: positive in, negative out.</summary>
    public PoolLedger WithEntry(YearMonth month, decimal amount) =>
        Change(month, flow => amount > 0 ? flow with { In = flow.In + amount } : flow with { Out = flow.Out - amount });

    /// <summary>Takes back an entry added before (a correction or a delete, UC-018).</summary>
    public PoolLedger WithoutEntry(YearMonth month, decimal amount) => amount > 0
        ? Change(month, flow => flow with { In = flow.In - amount })
        : Change(month, flow => flow with { Out = flow.Out + amount });

    /// <summary>Sets the month budget of a month; 0 means it has none.</summary>
    public PoolLedger WithMonthBudget(YearMonth month, decimal amount) => Change(month, flow => flow with { MonthBudget = amount });

    public PoolStatement Statement(YearMonth month)
    {
        var carriedIn = Balance(_months.Where(m => m.Key < month));
        var flow = _months.GetValueOrDefault(month);
        return new PoolStatement(carriedIn, flow.In, flow.Out, flow.MonthBudget, carriedIn + flow.Net);
    }

    /// <summary>How much more this month can take without leaving this or any later month's pool negative (UC-022, C14).</summary>
    public decimal CanRaiseBy(YearMonth month) =>
        _months.Keys.Where(m => m > month).Select(m => Statement(m).Balance).Append(Statement(month).Balance).Min();

    /// <summary>C14: the first month whose pool would be negative, as the error every write returns.</summary>
    public Result EnsureNeverNegative()
    {
        var balance = 0m;
        foreach (var (month, flow) in _months)
        {
            balance += flow.Net;
            if (balance < 0)
            {
                return Result.Fail($"Pool for {month} would be {Money.Format(balance)}");
            }
        }

        return Result.Ok();
    }

    private static decimal Balance(IEnumerable<KeyValuePair<YearMonth, Flow>> months) => months.Sum(m => m.Value.Net);

    private PoolLedger Change(YearMonth month, Func<Flow, Flow> change) =>
        new(_months.SetItem(month, change(_months.GetValueOrDefault(month))));

    private readonly record struct Flow(decimal In, decimal Out, decimal MonthBudget)
    {
        public decimal Net => In - Out - MonthBudget;
    }
}
