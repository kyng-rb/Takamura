namespace Takamura.Application.Features.Health;

/// <summary>The README's "Success looks like" list as checks (UC-038), in this order.</summary>
public enum HealthCode
{
    MonthClosed,
    NoOverspending,
    SinkingFundsOnTrack,
    PaidFromFund,
    SchedulesHealthy,
    NoStaleRates,
}

/// <summary>What a check is about: an envelope, fund, cycle, month budget, scheduled bill or bill, with the amount that matters (in dollars, a bill's in its own currency).</summary>
public sealed record HealthItem(int Id, string Name, decimal? Amount);

public sealed record HealthCheck(HealthCode Code, bool Ok, string Detail, IReadOnlyList<HealthItem> Items);

/// <summary><see cref="Ok"/> when every check is.</summary>
public sealed record MonthHealth(string Month, bool Ok, IReadOnlyList<HealthCheck> Checks);
