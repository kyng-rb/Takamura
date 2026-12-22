using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.Create;

public sealed record CreateBudgetInput(string? Title);

public sealed record CreateBudgetOutput(int Id, string Title, BudgetRole Role, bool Archived, string RowVersion) : IVersioned;

/// <summary>UC-013: a new budget owned by the caller. Copying categories (A1) comes with Categories (build order step 3).</summary>
public sealed class CreateBudgetService(TakamuraDbContext db, ICurrentUser currentUser)
{
    private const string Duplicate = "A budget with this title already exists";

    public async Task<Result<CreateBudgetOutput>> Handle(CreateBudgetInput input, CancellationToken cancellationToken)
    {
        var title = Title(input.Title);
        if (title.IsFailed)
        {
            return title.ToResult();
        }

        if (await db.Budgets.AnyAsync(b => b.OwnerUserId == currentUser.Id && b.Title == title.Value, cancellationToken))
        {
            return Result.Fail(Duplicate);
        }

        var budget = Budget.Create(title.Value, currentUser.Id);
        return await Save(budget, cancellationToken)
            ? new CreateBudgetOutput(budget.Id, budget.Title, BudgetRole.Owner, budget.IsArchived, RowVersions.Format(budget.RowVersion))
            : Result.Fail(Duplicate);
    }

    private static Result<string> Title(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Result.Fail("Title is required");
        }

        return trimmed.Length > Budget.MaxTitleLength
            ? Result.Fail($"Title must be at most {Budget.MaxTitleLength} characters")
            : trimmed;
    }

    // The unique index answers when another request created the same title between the check and the save.
    private async Task<bool> Save(Budget budget, CancellationToken cancellationToken)
    {
        db.Budgets.Add(budget);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return false;
        }
    }
}
