using Microsoft.EntityFrameworkCore;

namespace Takamura.Application.Infrastructure.Database;

/// <summary>The one DbContext. Each feature's IEntityTypeConfiguration lives next to its entity and is applied here.</summary>
public sealed class TakamuraDbContext(DbContextOptions<TakamuraDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TakamuraDbContext).Assembly);
}
