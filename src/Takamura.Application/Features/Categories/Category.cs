using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.Categories;

/// <summary>Groups subcategories in one budget's tree (DEC-004). It has no type and no archived state of its own (UC-009).</summary>
public sealed class Category : EntityBase
{
    private Category(int budgetId, string description, int sortOrder)
    {
        BudgetId = budgetId;
        Description = description;
        SortOrder = sortOrder;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public string Description { get; private set; }

    public int SortOrder { get; private set; }

    public ICollection<SubCategory> SubCategories { get; private set; } = [];

    /// <summary>A category and its subcategories, ordered as given, saved together (C9).</summary>
    public static Category Create(int budgetId, string description, int sortOrder, IEnumerable<(string Description, SubCategoryType Type)> subCategories) =>
        WithSubCategories(new Category(budgetId, description, sortOrder), subCategories);

    /// <summary>The same, for a budget saved in the same transaction (UC-013 A1).</summary>
    public static Category Create(Budget budget, string description, int sortOrder, IEnumerable<(string Description, SubCategoryType Type)> subCategories) =>
        WithSubCategories(new Category(0, description, sortOrder) { Budget = budget }, subCategories);

    private static Category WithSubCategories(Category category, IEnumerable<(string Description, SubCategoryType Type)> subCategories)
    {
        var order = 0;
        foreach (var (subDescription, type) in subCategories)
        {
            category.SubCategories.Add(new SubCategory(subDescription, type, ++order));
        }

        return category;
    }
}

/// <summary>An envelope (C13): every amount belongs to one.</summary>
public sealed class SubCategory : EntityBase
{
    internal SubCategory(string description, SubCategoryType type, int sortOrder)
    {
        Description = description;
        Type = type;
        SortOrder = sortOrder;
    }

    public int CategoryId { get; private set; }

    public Category Category { get; private set; } = null!;

    public string Description { get; private set; }

    public SubCategoryType Type { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsArchived { get; private set; }

    public static SubCategory Create(int categoryId, string description, SubCategoryType type, int sortOrder) =>
        new(description, type, sortOrder) { CategoryId = categoryId };
}
