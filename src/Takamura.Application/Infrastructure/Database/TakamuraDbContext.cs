using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Invitations;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Infrastructure.Database;

/// <summary>
/// The one DbContext. Each feature's IEntityTypeConfiguration lives next to its entity and is applied here;
/// the conventions every entity shares are set once here (docs/ARCHITECTURE.md, Database).
/// </summary>
public sealed class TakamuraDbContext(DbContextOptions<TakamuraDbContext> options, CurrentUser currentUser) : DbContext(options)
{
    /// <summary>Hides deleted rows from every read (C6, NFR-DATA-07).</summary>
    public const string SoftDeleteFilter = "SoftDelete";

    /// <summary>The same rule in SQL, for unique indexes that ignore deleted rows (NFR-DATA-07).</summary>
    public const string NotDeletedSql = $"[{nameof(EntityBase.Status)}] <> '{nameof(EntityStatus.Deleted)}'";

    /// <summary>A caller sees only the budgets they are a member of (C1, NFR-SEC-03). Nobody signed in sees none.</summary>
    public const string MembershipFilter = "Membership";

    public DbSet<User> Users => Set<User>();

    public DbSet<Budget> Budgets => Set<Budget>();

    public DbSet<BudgetMember> BudgetMembers => Set<BudgetMember>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<SubCategory> SubCategories => Set<SubCategory>();

    public DbSet<PoolEntry> PoolEntries => Set<PoolEntry>();

    public DbSet<MonthBudget> MonthBudgets => Set<MonthBudget>();

    public DbSet<Allocation> Allocations => Set<Allocation>();

    public DbSet<Bill> Bills => Set<Bill>();

    public DbSet<BillLine> BillLines => Set<BillLine>();

    public DbSet<SinkingFundTarget> SinkingFundTargets => Set<SinkingFundTarget>();

    public DbSet<BudgetInvitation> BudgetInvitations => Set<BudgetInvitation>();

    private int? CurrentUserId => currentUser.SignedInId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().HaveMaxLength(100);
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20).AreUnicode(false);
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<decimal>().HavePrecision(18, Money.Decimals);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TakamuraDbContext).Assembly);

        foreach (var type in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => t.IsAssignableTo(typeof(EntityBase))))
        {
            var entity = modelBuilder.Entity(type);
            entity.Property(nameof(EntityBase.RowVersion)).IsRowVersion();
            entity.HasQueryFilter(SoftDeleteFilter, NotDeleted(type));
        }

        modelBuilder.Entity<Budget>().HasQueryFilter(MembershipFilter, b => b.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<Category>().HasQueryFilter(MembershipFilter, c => c.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<SubCategory>().HasQueryFilter(MembershipFilter, s => s.Category.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<PoolEntry>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<MonthBudget>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<Allocation>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<Bill>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<SinkingFundTarget>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));
        modelBuilder.Entity<BudgetInvitation>().HasQueryFilter(MembershipFilter, e => e.Budget.Members.Any(m => m.UserId == CurrentUserId));

        // A line is part of its bill: it goes when the bill goes, and only the bill's members see it.
        modelBuilder.Entity<BillLine>().HasQueryFilter(SoftDeleteFilter, l => l.Bill.Status != EntityStatus.Deleted);
        modelBuilder.Entity<BillLine>().HasQueryFilter(MembershipFilter, l => l.Bill.Budget.Members.Any(m => m.UserId == CurrentUserId));
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<EntityBase>().ToList())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.MarkCreated(now, currentUser.SignedInId);
            }
            else if (entry.State == EntityState.Deleted)
            {
                // Soft delete (C6): removing an entity keeps its row, marked Deleted.
                entry.State = EntityState.Modified;
                entry.Entity.MarkDeleted(now, currentUser.SignedInId);
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.MarkUpdated(now, currentUser.SignedInId);
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private static LambdaExpression NotDeleted(Type type)
    {
        var entity = Expression.Parameter(type, "entity");
        var status = Expression.Property(entity, nameof(EntityBase.Status));
        return Expression.Lambda(Expression.NotEqual(status, Expression.Constant(EntityStatus.Deleted)), entity);
    }
}
