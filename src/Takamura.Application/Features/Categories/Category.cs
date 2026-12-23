using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.Categories;

/// <summary>Groups subcategories in one budget's tree (DEC-004). It has no type and no archived state of its own (UC-009).</summary>
public sealed class Category : EntityBase, IBudgetRow
{
    private Category(int budgetId, string description, string? icon, int sortOrder)
    {
        BudgetId = budgetId;
        Description = description;
        Icon = icon;
        SortOrder = sortOrder;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public string Description { get; private set; }

    /// <summary>The key of its picture (DEC-023), or none.</summary>
    public string? Icon { get; private set; }

    public int SortOrder { get; private set; }

    public ICollection<SubCategory> SubCategories { get; private set; } = [];

    public void Rename(string description) => Description = description;

    public void Picture(string? icon) => Icon = icon;

    /// <summary>Its position among its siblings; <see cref="SortOrders"/> keeps them 1, 2, 3… (UC-011 A6).</summary>
    public void Order(int sortOrder) => SortOrder = sortOrder;

    /// <summary>A category and its subcategories, ordered as given, saved together (C9).</summary>
    public static Category Create(int budgetId, string description, string? icon, int sortOrder, IEnumerable<NewEnvelope> envelopes) =>
        WithSubCategories(new Category(budgetId, description, icon, sortOrder), envelopes);

    /// <summary>The same, for a budget saved in the same transaction (UC-013 A1).</summary>
    public static Category Create(Budget budget, string description, string? icon, int sortOrder, IEnumerable<NewEnvelope> envelopes) =>
        WithSubCategories(new Category(0, description, icon, sortOrder) { Budget = budget }, envelopes);

    private static Category WithSubCategories(Category category, IEnumerable<NewEnvelope> envelopes)
    {
        var order = 0;
        foreach (var (subDescription, type, icon) in envelopes)
        {
            category.SubCategories.Add(new SubCategory(subDescription, type, icon, ++order));
        }

        return category;
    }
}

/// <summary>What a subcategory is created with; its position comes from its place in the list.</summary>
public sealed record NewEnvelope(string Description, SubCategoryType Type, string? Icon = null);

/// <summary>An envelope (C13): every amount belongs to one.</summary>
public sealed class SubCategory : EntityBase
{
    internal SubCategory(string description, SubCategoryType type, string? icon, int sortOrder)
    {
        Description = description;
        Type = type;
        Icon = icon;
        SortOrder = sortOrder;
    }

    public int CategoryId { get; private set; }

    public Category Category { get; private set; } = null!;

    public string Description { get; private set; }

    public SubCategoryType Type { get; private set; }

    /// <summary>The key of its picture (DEC-023), or none.</summary>
    public string? Icon { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsArchived { get; private set; }

    public static SubCategory Create(int categoryId, NewEnvelope envelope, int sortOrder) =>
        new(envelope.Description, envelope.Type, envelope.Icon, sortOrder) { CategoryId = categoryId };

    public void Rename(string description) => Description = description;

    public void Picture(string? icon) => Icon = icon;

    public void Order(int sortOrder) => SortOrder = sortOrder;

    /// <summary>UC-012: a label that changes no amount, so it can change at any time, also with closed months.</summary>
    public void Classify(SubCategoryType type) => Type = type;

    /// <summary>UC-011 A5: its history moves with it; the type stays (DEC-018).</summary>
    public void MoveTo(int categoryId) => CategoryId = categoryId;

    /// <summary>C12: no new rows land in it. The caller checks UC-011 A1 first.</summary>
    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;
}
