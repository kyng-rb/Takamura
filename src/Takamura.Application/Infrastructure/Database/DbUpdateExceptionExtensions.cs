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
}
