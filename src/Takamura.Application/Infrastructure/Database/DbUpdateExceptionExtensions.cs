using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Takamura.Application.Infrastructure.Database;

public static class DbUpdateExceptionExtensions
{
    // Takamura's uniqueness rules are all unique indexes (catalog §7), never unique constraints (2627).
    private const int UniqueIndexViolation = 2601;

    /// <summary>The save broke a unique index: another request wrote the same key first.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation };

    /// <summary>Saves, or answers false when a unique index rejects the save: the index is the one place that decides a duplicate.</summary>
    public static async Task<bool> TrySaveUnique(this DbContext db, CancellationToken cancellationToken)
    {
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
