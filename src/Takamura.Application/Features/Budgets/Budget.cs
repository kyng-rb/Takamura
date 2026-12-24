using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Features.Budgets;

/// <summary>The container of every allocation and bill (UC-013). Always in USD, so it has no currency (DEC-016).</summary>
public sealed class Budget : EntityBase
{
    public const int MaxTitleLength = 100;
    public const int DefaultHealthyRangePercent = 2;

    private Budget(string title, int ownerUserId)
    {
        Title = title;
        OwnerUserId = ownerUserId;
    }

    public string Title { get; private set; }

    public int OwnerUserId { get; private set; }

    public User Owner { get; private set; } = null!;

    public bool IsArchived { get; private set; }

    /// <summary>How far from what was assigned, in percent either way, spending still counts as on target (DEC-025).</summary>
    public int HealthyRangePercent { get; private set; } = DefaultHealthyRangePercent;

    public ICollection<BudgetMember> Members { get; private set; } = [];

    public void Rename(string title) => Title = title;

    public void SetHealthyRange(int percent) => HealthyRangePercent = percent;

    public static Result ValidateHealthyRange(int? percent) =>
        percent is < 0 or > 100 ? Result.Fail("Healthy range must be between 0 and 100") : Result.Ok();

    /// <summary>UC-005: the budget follows its owner member.</summary>
    public void TransferTo(int ownerUserId) => OwnerUserId = ownerUserId;

    /// <summary>C12: every write but the owner's rename, unarchive and delete is refused while archived.</summary>
    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;

    /// <summary>UC-015: deleting takes two deliberate steps, so only an archived budget can be deleted.</summary>
    public Result EnsureArchived() => IsArchived ? Result.Ok() : Result.Fail("Archive the budget before deleting it");

    /// <summary>A new budget and its owner's membership, saved together (C9).</summary>
    public static Budget Create(string title, int ownerUserId)
    {
        var budget = new Budget(title, ownerUserId);
        budget.Members.Add(BudgetMember.Owner(ownerUserId));
        return budget;
    }
}
