using FluentResults;
using Takamura.Application.Common;

namespace Takamura.Application.Features.Budgets;

/// <summary>The roles of catalog §2. Exactly one Owner per budget, enforced by the database.</summary>
public enum BudgetRole
{
    Owner,
    Editor,
    Viewer,
}

/// <summary>The roles an owner gives to someone else (UC-003, UC-005): there is only one Owner, and ownership moves only by transfer.</summary>
public static class MemberRoles
{
    private static readonly BudgetRole[] Given = [BudgetRole.Editor, BudgetRole.Viewer];

    public static Result<BudgetRole> Parse(string? role)
    {
        var name = Given.Select(r => r.ToString()).FirstOrDefault(n => string.Equals(n, role?.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null ? Result.Fail($"Role must be one of: {string.Join(", ", Given)}") : Enum.Parse<BudgetRole>(name);
    }
}

/// <summary>A user's role in a budget. C1: a caller sees a budget only through one of these.</summary>
public sealed class BudgetMember : EntityBase, IBudgetRow
{
    private BudgetMember(int userId, BudgetRole role)
    {
        UserId = userId;
        Role = role;
    }

    private BudgetMember(int budgetId, int userId, BudgetRole role)
        : this(userId, role) => BudgetId = budgetId;

    public int BudgetId { get; private set; }

    public int UserId { get; private set; }

    public BudgetRole Role { get; private set; }

    internal static BudgetMember Owner(int userId) => new(userId, BudgetRole.Owner);

    /// <summary>UC-005: a role change, or the two sides of a transfer.</summary>
    internal void Become(BudgetRole role) => Role = role;

    /// <summary>UC-004: joining through an invitation.</summary>
    internal static BudgetMember Join(int budgetId, int userId, BudgetRole role) => new(budgetId, userId, role);
}
