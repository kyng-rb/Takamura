using Takamura.Application.Common;

namespace Takamura.Application.Features.Categories;

/// <summary>A subcategory as the tree shows it (UC-010) and its change answers (UC-011).</summary>
public sealed record SubCategoryNode(int Id, string Description, SubCategoryType Type, string? Icon, int SortOrder, bool Archived, string RowVersion) : IVersioned
{
    internal static SubCategoryNode From(SubCategory subCategory) => new(
        subCategory.Id, subCategory.Description, subCategory.Type, subCategory.Icon, subCategory.SortOrder, subCategory.IsArchived, RowVersions.Format(subCategory.RowVersion));
}

/// <summary>A category counts as archived when all its subcategories are (UC-009).</summary>
public sealed record CategoryNode(int Id, string Description, string? Icon, int SortOrder, bool Archived, string RowVersion, IReadOnlyList<SubCategoryNode> SubCategories) : IVersioned
{
    /// <summary>A tracked category with its subcategories loaded, as the tree would show it with archived ones.</summary>
    internal static CategoryNode From(Category category)
    {
        var subCategories = category.SubCategories.Where(s => s.Status != EntityStatus.Deleted).OrderBy(s => s.SortOrder).ThenBy(s => s.Description).ToList();
        return new CategoryNode(
            category.Id, category.Description, category.Icon, category.SortOrder, subCategories.All(s => s.IsArchived), RowVersions.Format(category.RowVersion),
            [.. subCategories.Select(SubCategoryNode.From)]);
    }
}
