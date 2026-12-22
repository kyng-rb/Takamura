using System.Globalization;

namespace Takamura.Application.Tests;

/// <summary>A clock stopped at one instant, for rules that depend on today (C5).</summary>
public sealed class TestTime(DateTimeOffset now) : TimeProvider
{
    public static TestTime At(string utc) => new(DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture));

    public override DateTimeOffset GetUtcNow() => now;
}
