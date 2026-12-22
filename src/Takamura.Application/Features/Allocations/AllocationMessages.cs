using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.Allocations;

internal static class AllocationMessages
{
    public static readonly RowMessages Row = new("Allocation does not exist", "Allocation was changed by someone else");

    public static string Changed(string subCategory) => $"Allocation of {subCategory} was changed by someone else";
}
