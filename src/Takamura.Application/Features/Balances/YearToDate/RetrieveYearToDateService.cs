using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances.YearToDate;

/// <summary>No year: this year (GMT-6, C5). No through month: this month this year, December for a past year.</summary>
public sealed record RetrieveYearToDateInput(int BudgetId, int? Year, int? ThroughMonth);

/// <summary>One envelope's year: carriedIntoYear + assignedYtd − spentYtd = availableAtEnd, always (UC-032 step 3).</summary>
public sealed record EnvelopeYearToDate(
    int SubCategoryId, string SubCategory, SubCategoryType Type, bool Archived, decimal CarriedIntoYear, decimal AssignedYtd, decimal SpentYtd, decimal AvailableAtEnd);

public sealed record YearToDateTotals(decimal CarriedIntoYear, decimal AssignedYtd, decimal SpentYtd, decimal AvailableAtEnd);

public sealed record TypeYearToDate(SubCategoryType Type, decimal CarriedIntoYear, decimal AssignedYtd, decimal SpentYtd, decimal AvailableAtEnd);

public sealed record CategoryYearToDate(int CategoryId, string Category, IReadOnlyList<EnvelopeYearToDate> SubCategories, YearToDateTotals Subtotal);

public sealed record YearToDateReport(
    string Currency,
    int Year,
    int ThroughMonth,
    IReadOnlyList<CategoryYearToDate> Categories,
    IReadOnlyList<TypeYearToDate> ByType,
    YearToDateTotals Totals,
    decimal PoolInYtd,
    decimal PoolOutYtd,
    decimal MonthBudgetYtd,
    decimal PoolAtEnd);

/// <summary>UC-032: what each envelope got and spent from January through a month, computed on every read (README in-scope), for any member.</summary>
public sealed class RetrieveYearToDateService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<YearToDateReport>> Handle(RetrieveYearToDateInput input, CancellationToken cancellationToken)
    {
        var through = Through(input, Calendar.ThisMonth(time));
        return await access.Read(
            input.BudgetId, [.. through.Errors.Select(e => e.Message)], async () => Result.Ok(await Read(input.BudgetId, through.ValueOrDefault, cancellationToken)), cancellationToken);
    }

    private static Result<YearMonth> Through(RetrieveYearToDateInput input, YearMonth now)
    {
        var year = input.Year ?? now.Year;
        var month = input.ThroughMonth ?? (year == now.Year ? now.Month : 12);
        string[] errors = [.. YearErrors(year, now), .. MonthErrors(year, month, now)];
        return errors.Length > 0 ? Result.Fail(errors) : new YearMonth(year, month);
    }

    private static IEnumerable<string> YearErrors(int year, YearMonth now)
    {
        if (!YearMonth.IsYear(year))
        {
            yield return $"Year must be between {YearMonth.FirstYear} and {YearMonth.LastYear}";
        }
        else if (year > now.Year)
        {
            yield return "Year must not be in the future";
        }
    }

    private static IEnumerable<string> MonthErrors(int year, int month, YearMonth now)
    {
        if (Math.Clamp(month, 1, 12) != month)
        {
            yield return "Through month must be between 1 and 12";
        }
        else if (year == now.Year && month > now.Month)
        {
            yield return "Through month must not be in the future";
        }
    }

    private async Task<YearToDateReport> Read(int budgetId, YearMonth through, CancellationToken cancellationToken)
    {
        var tree = await EnvelopeTree.Load(db, budgetId, cancellationToken);
        var ledger = await balances.Envelopes(budgetId, through, cancellationToken);
        var months = Enumerable.Range(1, through.Month).Select(m => new YearMonth(through.Year, m)).ToList();
        var rows = tree.Select(e => (Envelope: e, Row: Row(e, months.Select(m => ledger.Month(e.Id, m)).ToList()))).ToList();

        // C12: an archived envelope shows only when something happened to it in the period or it still holds money.
        var shown = rows.Where(r => !r.Envelope.IsArchived || r.Row.AssignedYtd != 0 || r.Row.SpentYtd != 0 || r.Row.AvailableAtEnd != 0);
        var categories = EnvelopeTree.ByCategory(shown).Select(g => new CategoryYearToDate(g.Key.CategoryId, g.Key.Category, [.. g], Totals(g))).ToList();
        var byType = rows.Select(r => r.Row).GroupBy(r => r.Type).OrderBy(g => g.Key)
            .Select(g => new TypeYearToDate(g.Key, g.Sum(r => r.CarriedIntoYear), g.Sum(r => r.AssignedYtd), g.Sum(r => r.SpentYtd), g.Sum(r => r.AvailableAtEnd))).ToList();
        var pool = await balances.Pool(budgetId, cancellationToken);
        var statements = months.Select(pool.Statement).ToList();
        return new YearToDateReport(
            "USD", through.Year, through.Month, categories, byType, Totals(rows.Select(r => r.Row)),
            statements.Sum(s => s.In), statements.Sum(s => s.Out), statements.Sum(s => s.MonthBudget), statements[^1].Balance);
    }

    private static EnvelopeYearToDate Row(EnvelopeNode envelope, List<EnvelopeMonth> months) => new(
        envelope.Id, envelope.Name, envelope.Type, envelope.IsArchived, months[0].CarriedIn, months.Sum(m => m.Assigned), months.Sum(m => m.Spent), months[^1].Available);

    private static YearToDateTotals Totals(IEnumerable<EnvelopeYearToDate> rows)
    {
        var list = rows.ToList();
        return new YearToDateTotals(list.Sum(r => r.CarriedIntoYear), list.Sum(r => r.AssignedYtd), list.Sum(r => r.SpentYtd), list.Sum(r => r.AvailableAtEnd));
    }
}
