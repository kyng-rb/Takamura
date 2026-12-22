using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Run;

/// <summary>
/// One schedule's run (UC-030 run), as the budget's only writer: records each bill due by today, catching up after downtime,
/// or pauses with the reason and records nothing. A day that already has its bill (even a deleted one) is not recorded again.
/// </summary>
public sealed class ScheduledBillRun(TakamuraDbContext db)
{
    public const string NotAnEditor = "The author is no longer an editor of this budget";

    /// <summary>Answers how many bills were recorded.</summary>
    public async Task<int> Run(int scheduleId, DateOnly today, CancellationToken cancellationToken)
    {
        var budgetId = await Schedules().Where(s => s.Id == scheduleId).Select(s => (int?)s.BudgetId).SingleOrDefaultAsync(cancellationToken);
        if (budgetId is null)
        {
            return 0;
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var schedule = await Schedules().Include(s => s.Lines).SingleOrDefaultAsync(s => s.Id == scheduleId, cancellationToken);
        var recorded = schedule is null ? 0 : await Record(schedule, today, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return recorded;
    }

    private async Task<int> Record(ScheduledBill schedule, DateOnly today, CancellationToken cancellationToken)
    {
        var blocked = await Blocked(schedule, cancellationToken);
        var rates = await ExchangeRateResolver.Table(db, cancellationToken);
        var recorded = 0;
        while (schedule.IsDueOn(today))
        {
            if ((blocked ?? MissingRate(rates, schedule)) is { } problem)
            {
                schedule.Pause(problem);
                break;
            }

            if (!await AlreadyRecorded(schedule, cancellationToken))
            {
                db.Bills.Add(schedule.NextBill());
                recorded++;
            }

            schedule.Advance();
        }

        return recorded;
    }

    // What stops every date alike: an archived budget (C12), an author who can no longer write, an archived envelope.
    private async Task<string?> Blocked(ScheduledBill schedule, CancellationToken cancellationToken)
    {
        var archived = await db.Budgets.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .Where(b => b.Id == schedule.BudgetId).Select(b => b.IsArchived).SingleAsync(cancellationToken);
        if (archived)
        {
            return "Budget is archived";
        }

        var canWrite = await db.BudgetMembers.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .AnyAsync(m => m.BudgetId == schedule.BudgetId && m.UserId == schedule.AuthorUserId && m.Role != BudgetRole.Viewer, cancellationToken);
        if (!canWrite)
        {
            return NotAnEditor;
        }

        var ids = schedule.Lines.Select(l => l.SubCategoryId).ToList();
        var envelope = await db.SubCategories.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .Where(s => ids.Contains(s.Id) && s.IsArchived).OrderBy(s => s.Description).Select(s => s.Description).FirstOrDefaultAsync(cancellationToken);
        return envelope is null ? null : $"SubCategory {envelope} is archived";
    }

    // C4: a bill in córdobas needs a rate on or before its date; each date is checked as it comes.
    private static string? MissingRate(RateTable rates, ScheduledBill schedule) =>
        rates.On(schedule.Currency, schedule.NextDate) is null ? RateTable.Missing(schedule.NextDate) : null;

    private Task<bool> AlreadyRecorded(ScheduledBill schedule, CancellationToken cancellationToken) =>
        db.Bills.IgnoreQueryFilters().AnyAsync(b => b.ScheduledBillId == schedule.Id && b.Date == schedule.NextDate, cancellationToken);

    private IQueryable<ScheduledBill> Schedules() => db.ScheduledBills.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter]);
}
