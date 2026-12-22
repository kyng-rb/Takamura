using Takamura.Application.Common;

namespace Takamura.Application.Features.Budgets;

/// <summary>The roles of catalog §2. Exactly one Owner per budget, enforced by the database.</summary>
public enum BudgetRole
{
    Owner,
    Editor,
    Viewer,
}

/// <summary>A user's role in a budget. C1: a caller sees a budget only through one of these.</summary>
public sealed class BudgetMember : EntityBase
{
    private BudgetMember(int userId, BudgetRole role)
    {
        UserId = userId;
        Role = role;
    }

    public int BudgetId { get; private set; }

    public int UserId { get; private set; }

    public BudgetRole Role { get; private set; }

    internal static BudgetMember Owner(int userId) => new(userId, BudgetRole.Owner);
}
