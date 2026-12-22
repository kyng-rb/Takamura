using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Takamura.Application.Infrastructure.Database;

public static class DbUpdateExceptionExtensions
{
    /// <summary>The save broke a unique index: another request wrote the same key first.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
