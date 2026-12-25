using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Features.ScheduledBills;

/// <summary>Never stored: Ended once the next date is past the end date (or past its only day), Paused while a run left an error, else Active (UC-030).</summary>
public enum ScheduleState
{
    Active,
    Paused,
    Ended,
}

/// <summary>A schedule's definition once checked (UC-030 define): a bill without its date, and when it repeats.</summary>
internal sealed record ScheduleDraft(BillContent Bill, Repetition Repeats, DateOnly? EndDate);

/// <summary>A fixed bill (Hipoteca, Netflix, Claro) recorded on its days by the background run (UC-030). It only records; Takamura never pays.</summary>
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

    public ScheduleFrequency Frequency { get; private set; }

    /// <summary>Only when Monthly: 1 to 28, or 0 for the last day of the month.</summary>
    public int? DayOfMonth { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    /// <summary>The next day it records a bill on.</summary>
    public DateOnly NextDate { get; private set; }

    /// <summary>Why the last run recorded nothing; the schedule is Paused until it is changed.</summary>
    public string? LastError { get; private set; }

    /// <summary>Who defined it: its bills are recorded in their name, while they can still write in the budget.</summary>
    public int AuthorUserId { get; private set; }

    public Repetition Repeats => new(Frequency, StartDate, DayOfMonth);

    /// <summary>The same rule as <see cref="ScheduleState.Ended"/>, for a query.</summary>
    internal static Expression<Func<ScheduledBill, bool>> NotEnded { get; } =
        s => s.Frequency == ScheduleFrequency.Once ? s.NextDate <= s.StartDate : s.EndDate == null || s.NextDate <= s.EndDate;

    public ScheduleState State => LastDate is { } last && NextDate > last ? ScheduleState.Ended : LastError is null ? ScheduleState.Active : ScheduleState.Paused;

    private DateOnly? LastDate => Frequency == ScheduleFrequency.Once ? StartDate : EndDate;

    internal static ScheduledBill Create(int budgetId, int authorUserId, ScheduleDraft draft, DateOnly today)
    {
        var schedule = new ScheduledBill(budgetId, authorUserId, draft.Bill.Merchant, draft.Bill.Description, draft.Bill.Currency);
        schedule.Replace(draft, today);
        return schedule;
    }

    /// <summary>
    /// A new definition, counted again from the start date or today, whichever is later; it clears the error, so this is how a
    /// paused schedule resumes. One that happens once and keeps its day keeps its turn too: still to be recorded, or already Ended. The caller removes the old lines from the context first: they have no history of their own.
    /// </summary>
    internal void Replace(ScheduleDraft draft, DateOnly today)
    {
        (Merchant, Description, Currency) = (draft.Bill.Merchant, draft.Bill.Description, draft.Bill.Currency);
        var sameDay = IsOnceOn(draft.Repeats.StartDate) && draft.Repeats.Frequency == ScheduleFrequency.Once;
        ((Frequency, StartDate, DayOfMonth), EndDate) = (draft.Repeats, draft.EndDate);
        Lines.Clear();
        var position = 0;
        foreach (var line in draft.Bill.Lines)
        {
            Lines.Add(new ScheduledBillLine(++position, line.SubCategoryId, line.Description, line.Quantity, line.Amount));
        }

        NextDate = sameDay ? NextDate : Repeats.OnOrAfter(today);
        LastError = null;
    }

    public bool IsOnceOn(DateOnly day) => Frequency == ScheduleFrequency.Once && StartDate == day;

    public bool IsDueOn(DateOnly today) => State == ScheduleState.Active && NextDate <= today;

    /// <summary>The bill this schedule records on its next date, as UC-025 would record it.</summary>
    public Bill NextBill() => Bill.Create(
        BudgetId, NextDate, Merchant, Description, Currency, Lines.OrderBy(l => l.Position).Select(l => new NewBillLine(l.SubCategoryId, l.OriginalAmount, l.Description, l.Quantity)), Id);

    public void Advance() => NextDate = Repeats.OnOrAfter(NextDate.AddDays(1));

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

public sealed class ScheduledBillConfiguration : IEntityTypeConfiguration<ScheduledBill>
{
    public void Configure(EntityTypeBuilder<ScheduledBill> builder)
    {
        builder.ToTable("ScheduledBills", t => t.HasCheckConstraint("CK_ScheduledBills_DayOfMonth", 
            $"([Frequency] = '{ScheduleFrequency.Monthly}' AND [DayOfMonth] IS NOT NULL AND [DayOfMonth] BETWEEN {Repetition.LastDay} AND {Repetition.MaxDay}) OR ([Frequency] <> '{ScheduleFrequency.Monthly}' AND [DayOfMonth] IS NULL)"));
        builder.Property(s => s.Currency).HasColumnName("CurrencyCode").HasMaxLength(3);
        builder.Property(s => s.LastError).HasMaxLength(ScheduledBill.MaxErrorLength);
        builder.Ignore(s => s.State);
        builder.Ignore(s => s.Repeats);
        // The default is only for the rows from before there was a choice: every one was monthly.
        builder.Property(s => s.Frequency).HasDefaultValue(ScheduleFrequency.Monthly).ValueGeneratedNever();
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
