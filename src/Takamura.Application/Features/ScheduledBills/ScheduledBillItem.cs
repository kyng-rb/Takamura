using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills;

/// <summary>The definition as UC-030 receives it; changing it (PATCH) keeps every field left out (null).</summary>
public sealed record ScheduledBillBody(
    string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines, string? Frequency, int? DayOfMonth, DateOnly? StartDate, DateOnly? EndDate);

/// <summary>A line as saved, in the schedule's currency.</summary>
public sealed record ScheduledLine(int Position, int SubCategoryId, string SubCategory, string? Description, decimal? Quantity, decimal Amount);

/// <summary>A schedule as UC-030 answers it: amounts in its own currency; <see cref="State"/> computed (see <see cref="ScheduleState"/>).</summary>
public sealed record ScheduledBillItem(
    int Id,
    string Merchant,
    string Description,
    Currency Currency,
    IReadOnlyList<ScheduledLine> Lines,
    decimal OriginalTotal,
    ScheduleFrequency Frequency,
    int? DayOfMonth,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly NextDate,
    ScheduleState State,
    string? LastError,
    Author Author,
    string RowVersion) : IVersioned;

/// <summary>What the UC-030 actions share: their messages, the checks on a definition and how a schedule is read.</summary>
internal static class ScheduledBillItems
{
    public static readonly RowMessages Messages = new("Scheduled bill does not exist", "Scheduled bill was changed by someone else");

    /// <summary>The bill's fields as UC-025 checks them (not its date or rate: each run checks those), then when it repeats; every error together (C8).</summary>
    public static Result<ScheduleDraft> Validate(ScheduledBillBody body)
    {
        var bill = BillDrafts.Content(body.Merchant, body.Description, body.Currency, body.Lines);
        var frequency = EnumNames.Parse<ScheduleFrequency>(body.Frequency, "Frequency");
        var day = frequency is { IsSuccess: true, Value: ScheduleFrequency.Monthly } ? Day(body.DayOfMonth) : Result.Ok<int?>(null);
        var end = frequency is { IsSuccess: true, Value: ScheduleFrequency.Once } ? null : body.EndDate;
        var errors = new IResultBase[] { bill, frequency, day }.SelectMany(r => r.Errors).Select(e => e.Message).Concat(Dates(body.StartDate, end)).ToList();
        return errors.Count > 0 ? Result.Fail(errors) : new ScheduleDraft(bill.Value, new Repetition(frequency.Value, body.StartDate!.Value, day.Value), end);
    }

    /// <summary>One that happens once in the past would never be recorded.</summary>
    public static Result NotPast(Repetition repeats, DateOnly today) => repeats.Frequency == ScheduleFrequency.Once && repeats.StartDate < today
        ? Result.Fail("Start date must be today or later for a bill that happens once")
        : Result.Ok();

    private static Result<int?> Day(int? dayOfMonth) => dayOfMonth is >= Repetition.LastDay and <= Repetition.MaxDay
        ? dayOfMonth
        : Result.Fail($"Day of month must be between {Repetition.LastDay} and {Repetition.MaxDay}");

    private static string[] Dates(DateOnly? start, DateOnly? end) => (start, end) switch
    {
        (null, _) => ["Start date is required"],
        ({ } from, { } to) when to < from => ["End date must be on or after the start date"],
        _ => [],
    };

    /// <summary>Schedules with their envelope names and author (a deleted user keeps their name here), in the order given.</summary>
    public static async Task<List<ScheduledBillItem>> Read(TakamuraDbContext db, IReadOnlyList<ScheduledBill> schedules, CancellationToken cancellationToken)
    {
        var ids = schedules.SelectMany(s => s.Lines).Select(l => l.SubCategoryId).Distinct().ToList();
        var names = await db.SubCategories.IgnoreQueryFilters().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Description, cancellationToken);
        var authorIds = schedules.Select(s => s.AuthorUserId).Distinct().ToList();
        var authors = await db.Users.IgnoreQueryFilters([TakamuraDbContext.SoftDeleteFilter]).Where(u => authorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
        return [.. schedules.Select(s => Item(s, names, authors))];
    }

    public static async Task<ScheduledBillItem> Read(TakamuraDbContext db, ScheduledBill schedule, CancellationToken cancellationToken) =>
        (await Read(db, [schedule], cancellationToken))[0];

    private static ScheduledBillItem Item(ScheduledBill s, Dictionary<int, string> names, Dictionary<int, string> authors)
    {
        var lines = s.Lines.OrderBy(l => l.Position).Select(l => new ScheduledLine(l.Position, l.SubCategoryId, names[l.SubCategoryId], l.Description, l.Quantity, l.OriginalAmount)).ToList();
        return new ScheduledBillItem(
            s.Id, s.Merchant, s.Description, s.Currency, lines, lines.Sum(l => l.Amount), s.Frequency, s.DayOfMonth, s.StartDate, s.EndDate, s.NextDate, s.State, s.LastError,
            new Author(s.AuthorUserId, authors[s.AuthorUserId]), RowVersions.Format(s.RowVersion));
    }
}
