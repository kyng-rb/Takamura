using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.Change;

/// <summary>Absent or null keeps the value.</summary>
public sealed record ChangeBudgetInput(int BudgetId, string? Title, bool? Archived, string? IfMatch, int? HealthyRangePercent = null);

/// <summary>UC-015: rename, archive or unarchive a budget, or set its healthy range (DEC-025); the owner only. Answers the budget as UC-014 shows it.</summary>
public sealed class ChangeBudgetService(TakamuraDbContext db, BudgetAccess access, ICurrentUser currentUser)
{
    public async Task<Result<BudgetSummary>> Handle(ChangeBudgetInput input, CancellationToken cancellationToken)
    {
        var title = input.Title is null ? Result.Ok<string?>(null) : Text.Required(input.Title, "Title", Budget.MaxTitleLength).Map(t => (string?)t);
        var valid = Result.Merge(title.ToResult(), Budget.ValidateHealthyRange(input.HealthyRangePercent));
        if (valid.IsFailed)
        {
            return valid;
        }

        // UC-013: unique among the owner's budgets, ignoring case (the column's collation).
        var twin = title.Value is { } newTitle && await db.Budgets.AnyAsync(b => b.Id != input.BudgetId && b.OwnerUserId == currentUser.Id && b.Title == newTitle, cancellationToken);
        var budget = await access.ManageBudget(input.BudgetId, input.IfMatch, budget =>
        {
            if (twin)
            {
                return Result.Fail("A budget with this title already exists");
            }

            Apply(budget, title.Value, input);
            return Result.Ok();
        }, cancellationToken);
        return budget.IsFailed ? budget.ToResult() : (await BudgetSummaries.Read(db.Budgets.Where(b => b.Id == input.BudgetId), currentUser.Id, cancellationToken))[0];
    }

    private static void Apply(Budget budget, string? title, ChangeBudgetInput input)
    {
        if (title is not null)
        {
            budget.Rename(title);
        }

        if (input.HealthyRangePercent is { } percent)
        {
            budget.SetHealthyRange(percent);
        }

        if (input.Archived == true)
        {
            budget.Archive();
        }
        else if (input.Archived == false)
        {
            budget.Unarchive();
        }
    }
}
