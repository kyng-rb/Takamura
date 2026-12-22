using Takamura.Application.Common;
using Takamura.Application.Features.Categories;

namespace Takamura.Application.Features.Budgets;

/// <summary>A money row on one envelope of one budget (catalog §4.1): an allocation, a sinking-fund cycle.</summary>
public abstract class EnvelopeRow : EntityBase, IBudgetRow
{
    protected EnvelopeRow()
    {
    }

    protected EnvelopeRow(int budgetId, int subCategoryId) => (BudgetId, SubCategoryId) = (budgetId, subCategoryId);

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public int SubCategoryId { get; private set; }

    public SubCategory SubCategory { get; private set; } = null!;
}
