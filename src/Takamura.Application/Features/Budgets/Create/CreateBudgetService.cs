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
        var title = input.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            return Result.Fail("Title is required");
        }

        if (title.Length > Budget.MaxTitleLength)
        {
            return Result.Fail($"Title must be at most {Budget.MaxTitleLength} characters");
        }

        if (await db.Budgets.AnyAsync(b => b.OwnerUserId == currentUser.Id && b.Title == title, cancellationToken))
        {
            return Result.Fail(Duplicate);
        }

        var budget = Budget.Create(title, currentUser.Id);
        db.Budgets.Add(budget);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Fail(Duplicate);
        }

        return new CreateBudgetOutput(budget.Id, budget.Title, BudgetRole.Owner, budget.IsArchived, RowVersions.Format(budget.RowVersion));
    }
}
