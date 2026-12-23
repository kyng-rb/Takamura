using Takamura.Application.Common;

namespace Takamura.Application.Features.Categories;

/// <summary>A subcategory as its creation returns it (UC-009), with its version for later changes (UC-011).</summary>
public sealed record SubCategorySummary(int Id, string Description, SubCategoryType Type, string? Icon, string RowVersion) : IVersioned
{
    internal static SubCategorySummary From(SubCategory subCategory) =>
        new(subCategory.Id, subCategory.Description, subCategory.Type, subCategory.Icon, RowVersions.Format(subCategory.RowVersion));
}
