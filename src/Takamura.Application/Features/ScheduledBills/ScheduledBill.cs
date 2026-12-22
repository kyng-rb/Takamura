using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Features.ScheduledBills;

/// <summary>Never stored: Ended once the next date is past the end date, Paused while a run left an error, else Active (UC-030).</summary>
public enum ScheduleState
{
    Active,
    Paused,
    Ended,
}

/// <summary>A schedule's definition once checked (UC-030 define): a bill without its date, and when it repeats.</summary>
internal sealed record ScheduleDraft(BillContent Bill, int DayOfMonth, DateOnly StartDate, DateOnly? EndDate);

/// <summary>A fixed bill (Hipoteca, Netflix, Claro) recorded on its day every month by the background run (UC-030). It only records; Takamura never pays.</summary>
public sealed class ScheduledBill : EntityBase, IBudgetRow
{
    public const int MaxErrorLength = 300;

    private ScheduledBill(int budgetId, int authorUserId, string merchant, string description, Currency currency)
    {
        BudgetId = budgetId;
        AuthorUserId = authorUserId;
        Merchant = merchant;
        Description = description;
        Currency = currency;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public string Merchant { get; private set; }

    public string Description { get; private set; }

    public Currency Currency { get; private set; }

    public ICollection<ScheduledBillLine> Lines { get; private set; } = [];

    /// <summary>1 to 28, or 0 for the last day of the month.</summary>
    public int DayOfMonth { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    /// <summary>The next day it records a bill on.</summary>
    public DateOnly NextDate { get; private set; }

    /// <summary>Why the last run recorded nothing; the schedule is Paused until it is changed.</summary>
    public string? LastError { get; private set; }

    /// <summary>Who defined it: its bills are recorded in their name, while they can still write in the budget.</summary>
    public int AuthorUserId { get; private set; }

    public ScheduleState State => EndDate is { } end && NextDate > end ? ScheduleState.Ended : LastError is null ? ScheduleState.Active : ScheduleState.Paused;

    internal static ScheduledBill Create(int budgetId, int authorUserId, ScheduleDraft draft, DateOnly today)
    {
        var schedule = new ScheduledBill(budgetId, authorUserId, draft.Bill.Merchant, draft.Bill.Description, draft.Bill.Currency);
        schedule.Replace(draft, today);
        return schedule;
    }

    /// <summary>
    /// A new definition, counted again from the start date or today, whichever is later; it clears the error, so this is how a
    /// paused schedule resumes. The caller removes the old lines from the context first: they have no history of their own.
    /// </summary>
    internal void Replace(ScheduleDraft draft, DateOnly today)
    {
        (Merchant, Description, Currency) = (draft.Bill.Merchant, draft.Bill.Description, draft.Bill.Currency);
        (DayOfMonth, StartDate, EndDate) = (draft.DayOfMonth, draft.StartDate, draft.EndDate);
        Lines.Clear();
        var position = 0;
        foreach (var line in draft.Bill.Lines)
        {
            Lines.Add(new ScheduledBillLine(++position, line.SubCategoryId, line.Description, line.Quantity, line.Amount));
        }

        NextDate = ScheduleDays.OnOrAfter(DayOfMonth, StartDate > today ? StartDate : today);
        LastError = null;
    }

    public bool IsDueOn(DateOnly today) => State == ScheduleState.Active && NextDate <= today;

    /// <summary>The bill this schedule records on its next date, as UC-025 would record it.</summary>
    public Bill NextBill() => Bill.Create(
        BudgetId, NextDate, Merchant, Description, Currency, Lines.OrderBy(l => l.Position).Select(l => new NewBillLine(l.SubCategoryId, l.OriginalAmount, l.Description, l.Quantity)), Id);

    public void Advance() => NextDate = ScheduleDays.OnOrAfter(DayOfMonth, NextDate.AddDays(1));

    public void Pause(string error) => LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
}

/// <summary>One amount of a schedule's bill, in its currency. Part of its schedule: no history of its own.</summary>
public sealed class ScheduledBillLine : BillLineBase
{
    internal ScheduledBillLine(int position, int subCategoryId, string? description, decimal? quantity, decimal originalAmount)
        : base(position, subCategoryId, description, quantity, originalAmount)
    {
    }

    public int ScheduledBillId { get; private set; }

    public ScheduledBill ScheduledBill { get; private set; } = null!;
}

/// <summary>The days a schedule falls on (UC-030): the same day every month, 0 meaning the last.</summary>
public static class ScheduleDays
{
    public const int LastDay = 0;

    public const int MaxDay = 28;

    /// <summary>The first day on or after <paramref name="from"/> that the schedule falls on.</summary>
    public static DateOnly OnOrAfter(int dayOfMonth, DateOnly from)
    {
        var day = In(dayOfMonth, from.Year, from.Month);
        if (day >= from)
        {
            return day;
        }

        var next = from.AddMonths(1);
        return In(dayOfMonth, next.Year, next.Month);
    }

    private static DateOnly In(int dayOfMonth, int year, int month) =>
        new(year, month, dayOfMonth == LastDay ? DateTime.DaysInMonth(year, month) : dayOfMonth);
}

public sealed class ScheduledBillConfiguration : IEntityTypeConfiguration<ScheduledBill>
{
    public void Configure(EntityTypeBuilder<ScheduledBill> builder)
    {
        builder.ToTable("ScheduledBills", t => t.HasCheckConstraint("CK_ScheduledBills_DayOfMonth", $"[DayOfMonth] BETWEEN {ScheduleDays.LastDay} AND {ScheduleDays.MaxDay}"));
        builder.Property(s => s.Currency).HasColumnName("CurrencyCode").HasMaxLength(3);
        builder.Property(s => s.LastError).HasMaxLength(ScheduledBill.MaxErrorLength);
        builder.Ignore(s => s.State);
        builder.HasOne(s => s.Budget).WithMany().HasForeignKey(s => s.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Lines).WithOne(l => l.ScheduledBill).HasForeignKey(l => l.ScheduledBillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.BudgetId, s.NextDate });
        builder.HasIndex(s => s.NextDate);
    }
}

public sealed class ScheduledBillLineConfiguration : IEntityTypeConfiguration<ScheduledBillLine>
{
    public void Configure(EntityTypeBuilder<ScheduledBillLine> builder)
    {
        builder.ToTable("ScheduledBillLines", t => t.HasCheckConstraint("CK_ScheduledBillLines_OriginalAmount", "[OriginalAmount] > 0"));
        builder.Property(l => l.Quantity).HasPrecision(18, 3);
        builder.HasOne(l => l.SubCategory).WithMany().HasForeignKey(l => l.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.ScheduledBillId, l.Position }).IsUnique();
        builder.HasIndex(l => l.SubCategoryId);
    }
}
