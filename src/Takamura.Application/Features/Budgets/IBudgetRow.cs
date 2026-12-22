namespace Takamura.Application.Features.Budgets;

/// <summary>A row that belongs to one budget, addressed by its own id (DEC-019): its budget decides who may change it.</summary>
public interface IBudgetRow
{
    int Id { get; }

    int BudgetId { get; }
}

/// <summary>What <see cref="BudgetAccess.WriteRow{T}"/> says when the row is missing (404) or changed since it was read (412).</summary>
public sealed record RowMessages(string Missing, string Changed);
