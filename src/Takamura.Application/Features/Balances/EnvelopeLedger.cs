using System.Collections.Immutable;
using Takamura.Application.Common;

namespace Takamura.Application.Features.Balances;

/// <summary>One envelope in one month (catalog §4.2). <see cref="OverspentSince"/> starts the current run of negative months.</summary>
public sealed record EnvelopeMonth(decimal CarriedIn, decimal Assigned, decimal Spent, decimal Available, YearMonth? OverspentSince)
{
    public bool Overspent => Available < 0;
}

/// <summary>
/// Every envelope of one budget (catalog §4.2, README Rule 3): what was assigned and spent by month, carried from month to month.
/// Overspending stays in its envelope; it never touches the pool (catalog §4.4). Pure and immutable.
/// </summary>
public sealed class EnvelopeLedger
{
    private readonly ImmutableDictionary<int, ImmutableSortedDictionary<YearMonth, Flow>> _envelopes;

    private EnvelopeLedger(ImmutableDictionary<int, ImmutableSortedDictionary<YearMonth, Flow>> envelopes) => _envelopes = envelopes;

    public static EnvelopeLedger Empty { get; } = new(ImmutableDictionary<int, ImmutableSortedDictionary<YearMonth, Flow>>.Empty);

    public IReadOnlyList<int> SubCategories => [.. _envelopes.Keys.Order()];

    /// <summary>Sets Allocated(s, m): there is one allocation per envelope and month (UC-019).</summary>
    public EnvelopeLedger WithAssigned(int subCategoryId, YearMonth month, decimal amount) =>
        Change(subCategoryId, month, flow => flow with { Assigned = amount });

    /// <summary>Adds bill lines to Spent(s, m).</summary>
    public EnvelopeLedger WithSpent(int subCategoryId, YearMonth month, decimal amount) =>
        Change(subCategoryId, month, flow => flow with { Spent = flow.Spent + amount });

    public EnvelopeMonth Month(int subCategoryId, YearMonth month)
    {
        var months = _envelopes.GetValueOrDefault(subCategoryId, ImmutableSortedDictionary<YearMonth, Flow>.Empty);
        var (available, overspentSince) = (0m, (YearMonth?)null);
        foreach (var (key, flow) in months.TakeWhile(m => m.Key < month))
        {
            available += flow.Assigned - flow.Spent;
            overspentSince = available < 0 ? overspentSince ?? key : null;
        }

        var current = months.GetValueOrDefault(month);
        var after = available + current.Assigned - current.Spent;
        overspentSince = after < 0 ? overspentSince ?? month : null;
        return new EnvelopeMonth(available, current.Assigned, current.Spent, after, overspentSince);
    }

    private EnvelopeLedger Change(int subCategoryId, YearMonth month, Func<Flow, Flow> change)
    {
        var months = _envelopes.GetValueOrDefault(subCategoryId, ImmutableSortedDictionary<YearMonth, Flow>.Empty);
        return new(_envelopes.SetItem(subCategoryId, months.SetItem(month, change(months.GetValueOrDefault(month)))));
    }

    private readonly record struct Flow(decimal Assigned, decimal Spent);
}
