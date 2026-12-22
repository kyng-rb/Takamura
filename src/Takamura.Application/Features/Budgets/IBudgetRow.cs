namespace Takamura.Application.Features.Budgets;

/// <summary>A row that belongs to one budget, addressed by its own id (DEC-019): its budget decides who may change it.</summary>
public interface IBudgetRow
{
    int Id { get; }

    int BudgetId { get; }
}
