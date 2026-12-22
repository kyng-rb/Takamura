using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances.Monthly;

public enum SpendingGroupBy
{
    Category,
    Subcategory,
    Type,
}

public sealed record RetrieveMonthlySpendingInput(int BudgetId, int? FromYear = null, int? FromMonth = null, int? ToYear = null, int? ToMonth = null, string? GroupBy = null);

/// <summary>A category or subcategory (its id) or a type (<see cref="Id"/> and <see cref="Name"/> are the type's name).</summary>
public sealed record SpendingGroup(object Id, string Name);

public sealed record SpendingCell(decimal Assigned, decimal Spent);

/// <summary><see cref="Type"/> is the envelope's or the group's type; a category mixes types and has none.</summary>
public sealed record SpendingRow(SpendingGroup Group, SubCategoryType? Type, IReadOnlyList<SpendingCell> Cells, decimal AverageSpent, decimal AverageAssigned);

public sealed record SpendingTotals(string Month, decimal Assigned, decimal Spent, decimal MonthBudget, decimal PoolIn, decimal PoolOut, int MissingRateBills);

public sealed record MonthlySpending(string Currency, IReadOnlyList<string> Months, IReadOnlyList<SpendingRow> Rows, IReadOnlyList<SpendingTotals> Totals);

/// <summary>
/// UC-039: assigned and spent per group over at most 24 months, in tree order, with today's rate table (DEC-022). Goal 4 is
/// checked here: a fund's assigned line stays smooth while its spent spikes in the due month. Read only.
/// </summary>
public sealed class RetrieveMonthlySpendingService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public const int MaxMonths = 24;

    private static readonly string[] GroupNames = ["category", "subcategory", "type"];

    public async Task<Result<MonthlySpending>> Handle(RetrieveMonthlySpendingInput input, CancellationToken cancellationToken)
    {
        var range = Range(input, Calendar.ThisMonth(time));
        var groupBy = GroupBy(input.GroupBy);
        var errors = range.Errors.Concat(groupBy.Errors).Select(e => e.Message).ToList();
        return await access.Read(input.BudgetId, errors, async () => Result.Ok(await Read(input.BudgetId, range.Value, groupBy.Value, cancellationToken)), cancellationToken);
    }

    // No range: the 12 months up to this one (C5).
    private static Result<IReadOnlyList<YearMonth>> Range(RetrieveMonthlySpendingInput input, YearMonth now)
    {
        var to = Calendar.Month(input.ToYear, input.ToMonth, now);
        var from = Calendar.Month(input.FromYear, input.FromMonth, to.ValueOrDefault.Plus(-11));
        var valid = Result.Merge(from.ToResult(), to.ToResult());
        if (valid.IsFailed)
        {
            return Result.Fail(valid.Errors[0]);
        }

        var count = to.Value.MonthsSince(from.Value) + 1;
        return count switch
        {
            < 1 => Result.Fail("From must be less than or equal to To"),
            > MaxMonths => Result.Fail($"Range must be at most {MaxMonths} months"),
            _ => Enumerable.Range(0, count).Select(from.Value.Plus).ToList(),
        };
    }

    private static Result<SpendingGroupBy> GroupBy(string? groupBy)
    {
        var index = Array.FindIndex(GroupNames, n => string.Equals(n, groupBy?.Trim() ?? GroupNames[0], StringComparison.OrdinalIgnoreCase));
        return index < 0 ? Result.Fail($"Group by must be one of: {string.Join(", ", GroupNames)}") : (SpendingGroupBy)index;
    }

    private async Task<MonthlySpending> Read(int budgetId, IReadOnlyList<YearMonth> months, SpendingGroupBy groupBy, CancellationToken cancellationToken)
    {
        var ledger = await balances.Envelopes(budgetId, months[^1], cancellationToken);
        var envelopes = (await EnvelopeTree.Load(db, budgetId, cancellationToken))
            .Select(e => (Envelope: e, Cells: (IReadOnlyList<SpendingCell>)[.. months.Select(m => Cell(ledger.Month(e.Id, m)))]))
            .Where(e => !e.Envelope.IsArchived || e.Cells.Any(c => c.Assigned != 0 || c.Spent != 0))
            .ToList();
        var rows = groupBy switch
        {
            SpendingGroupBy.Subcategory => envelopes.Select(e => Row(new SpendingGroup(e.Envelope.Id, e.Envelope.Name), e.Envelope.Type, [e.Cells])),
            SpendingGroupBy.Type => envelopes.GroupBy(e => e.Envelope.Type).OrderBy(g => g.Key).Select(g => Row(new SpendingGroup(g.Key.ToString(), g.Key.ToString()), g.Key, [.. g.Select(e => e.Cells)])),
            _ => EnvelopeTree.ByCategory(envelopes).Select(g => Row(new SpendingGroup(g.Key.CategoryId, g.Key.Category), null, [.. g])),
        };
        return new MonthlySpending("USD", [.. months.Select(m => m.ToString())], [.. rows], await Totals(budgetId, months, envelopes.SelectMany(e => e.Cells.Select((c, i) => (i, c))), cancellationToken));
    }

    private static SpendingCell Cell(EnvelopeMonth month) => new(month.Assigned, month.Spent);

    private static SpendingRow Row(SpendingGroup group, SubCategoryType? type, IReadOnlyList<IReadOnlyList<SpendingCell>> members)
    {
        var cells = Enumerable.Range(0, members[0].Count).Select(i => new SpendingCell(members.Sum(m => m[i].Assigned), members.Sum(m => m[i].Spent))).ToList();
        return new SpendingRow(group, type, cells, Money.Round(cells.Average(c => c.Spent)), Money.Round(cells.Average(c => c.Assigned)));
    }

    private async Task<List<SpendingTotals>> Totals(int budgetId, IReadOnlyList<YearMonth> months, IEnumerable<(int Index, SpendingCell Cell)> cells, CancellationToken cancellationToken)
    {
        var byMonth = cells.ToLookup(c => c.Index, c => c.Cell);
        var pool = await balances.Pool(budgetId, cancellationToken);
        var rates = await ExchangeRateResolver.Table(db, cancellationToken);
        var missing = (await ExchangeRateResolver.ForeignBills(db, budgetId, months[0].FirstDay, months[^1].LastDay, cancellationToken))
            .Where(b => rates.On(b.Currency, b.Date) is null)
            .ToLookup(b => YearMonth.Of(b.Date));
        return [.. months.Select((m, i) =>
        {
            var statement = pool.Statement(m);
            return new SpendingTotals(m.ToString(), byMonth[i].Sum(c => c.Assigned), byMonth[i].Sum(c => c.Spent), statement.MonthBudget, statement.In, statement.Out, missing[m].Count());
        })];
    }
}
