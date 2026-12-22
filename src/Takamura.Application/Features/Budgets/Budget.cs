using Takamura.Application.Common;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Features.Budgets;

/// <summary>The container of every allocation and bill (UC-013). Always in USD, so it has no currency (DEC-016).</summary>
public sealed class Budget : EntityBase
{
    public const int MaxTitleLength = 100;

    private Budget(string title, int ownerUserId)
    {
        Title = title;
        OwnerUserId = ownerUserId;
    }

    public string Title { get; private set; }

    public int OwnerUserId { get; private set; }

    public User Owner { get; private set; } = null!;

    public bool IsArchived { get; private set; }

    public ICollection<BudgetMember> Members { get; private set; } = [];

    /// <summary>A new budget and its owner's membership, saved together (C9).</summary>
    public static Budget Create(string title, int ownerUserId)
    {
        var budget = new Budget(title, ownerUserId);
        budget.Members.Add(BudgetMember.Owner(ownerUserId));
        return budget;
    }
}
