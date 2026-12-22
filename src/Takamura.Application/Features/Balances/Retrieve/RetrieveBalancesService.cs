using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances.Retrieve;

/// <summary>Neither year nor month: this month in GMT-6 (C5). Year only: its twelve months.</summary>
public sealed record RetrieveBalancesInput(int BudgetId, int? Year, int? Month, bool OverspentOnly = false);

/// <summary>One envelope in one month (catalog §4.2). <see cref="OverspentSince"/> is the first month of the current negative run, "2027-01".</summary>
public sealed record EnvelopeBalance(
    int SubCategoryId, string SubCategory, SubCategoryType Type, bool Archived, decimal CarriedIn, decimal Assigned, decimal Spent, decimal Available, bool Overspent, string? OverspentSince);

public sealed record BalanceTotals(decimal Assigned, decimal Spent, decimal Available);

public sealed record TypeTotals(SubCategoryType Type, decimal Assigned, decimal Spent, decimal Available);

public sealed record CategoryBalances(int CategoryId, string Category, IReadOnlyList<EnvelopeBalance> SubCategories, BalanceTotals Subtotal);

/// <summary>A month: categories with the rows shown; <see cref="ByType"/> and <see cref="Totals"/> cover the whole budget (README Rule 4).</summary>
public sealed record MonthBalances(int Year, int Month, IReadOnlyList<CategoryBalances> Categories, IReadOnlyList<TypeTotals> ByType, BalanceTotals Totals);

public sealed record BalanceReport(string Currency, IReadOnlyList<MonthBalances> Months);

/// <summary>UC-031: every envelope's rollover (README Rule 3), computed on every read, for any member.</summary>
public sealed class RetrieveBalancesService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<BalanceReport>> Handle(RetrieveBalancesInput input, CancellationToken cancellationToken)
    {
        var months = Months(input);
        if (months.IsFailed)
        {
            return months.ToResult();
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Read(input, months.Value, cancellationToken);
    }

    private Result<List<YearMonth>> Months(RetrieveBalancesInput input) => (input.Year, input.Month) switch
    {
        (null, null) => new List<YearMonth> { Calendar.ThisMonth(time) },
        (null, _) => Result.Fail("Year is required"),
        ({ } year, null) => YearMonth.Create(year, 1).Map(_ => Enumerable.Range(1, 12).Select(m => new YearMonth(year, m)).ToList()),
        ({ } year, { } month) => YearMonth.Create(year, month).Map(m => new List<YearMonth> { m }),
    };

    private async Task<BalanceReport> Read(RetrieveBalancesInput input, List<YearMonth> months, CancellationToken cancellationToken)
    {
        var tree = await db.SubCategories.AsNoTracking()
            .Where(s => s.Category.BudgetId == input.BudgetId)
            .Select(s => new Envelope(s.Id, s.Description, s.Type, s.IsArchived, s.SortOrder, s.CategoryId, s.Category.Description, s.Category.SortOrder))
            .ToListAsync(cancellationToken);
        tree = [.. tree.OrderBy(e => e.CategoryOrder).ThenBy(e => e.Category, StringComparer.CurrentCulture).ThenBy(e => e.Order).ThenBy(e => e.Name, StringComparer.CurrentCulture)];
        var ledger = await balances.Envelopes(input.BudgetId, months[^1], cancellationToken);

        // C12: an archived envelope shows only while it still holds money (or owes it) in a returned month.
        var listed = tree.Where(e => !e.IsArchived || months.Any(m => ledger.Month(e.Id, m).Available != 0)).ToList();
        return new BalanceReport("USD", [.. months.Select(m => Month(m, tree, listed, ledger, input.OverspentOnly))]);
    }

    private static MonthBalances Month(YearMonth month, List<Envelope> tree, List<Envelope> listed, EnvelopeLedger ledger, bool overspentOnly)
    {
        var all = tree.Select(e => Row(e, ledger.Month(e.Id, month))).ToList();
        var shown = listed.Select(e => (Envelope: e, Row: Row(e, ledger.Month(e.Id, month)))).Where(r => !overspentOnly || r.Row.Overspent).ToList();
        var categories = shown.GroupBy(r => (r.Envelope.CategoryId, r.Envelope.Category))
            .Select(g => new CategoryBalances(g.Key.CategoryId, g.Key.Category, [.. g.Select(r => r.Row)], Totals(g.Select(r => r.Row))))
            .ToList();
        var byType = all.GroupBy(r => r.Type).OrderBy(g => g.Key)
            .Select(g => new TypeTotals(g.Key, g.Sum(r => r.Assigned), g.Sum(r => r.Spent), g.Sum(r => r.Available)))
            .ToList();
        return new MonthBalances(month.Year, month.Month, categories, byType, Totals(all));
    }

    private static EnvelopeBalance Row(Envelope envelope, EnvelopeMonth balance) => new(
        envelope.Id, envelope.Name, envelope.Type, envelope.IsArchived, balance.CarriedIn, balance.Assigned, balance.Spent, balance.Available,
        balance.Overspent, balance.OverspentSince?.ToString());

    private static BalanceTotals Totals(IEnumerable<EnvelopeBalance> rows)
    {
        var list = rows.ToList();
        return new BalanceTotals(list.Sum(r => r.Assigned), list.Sum(r => r.Spent), list.Sum(r => r.Available));
    }

    private sealed record Envelope(int Id, string Name, SubCategoryType Type, bool IsArchived, int Order, int CategoryId, string Category, int CategoryOrder);
}
