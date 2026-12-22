using System.Globalization;
using FluentResults;

namespace Takamura.Application.Common;

/// <summary>An output that carries its row's version, sent back as the ETag (C10, NFR-DATA-05).</summary>
public interface IVersioned
{
    /// <summary>The rowversion as text: a number that a JSON client can't round.</summary>
    string RowVersion { get; }
}

public static class RowVersions
{
    public static string Format(ulong rowVersion) => rowVersion.ToString(CultureInfo.InvariantCulture);

    /// <summary>C10: a write on an existing row names the version it read. Missing is 428, any other version 412.</summary>
    public static Result Check(ulong current, string? ifMatch, string changedMessage)
    {
        if (ifMatch is null)
        {
            return Result.Fail(new PreconditionRequiredError("If-Match is required"));
        }

        var version = ifMatch.Trim();
        version = version.StartsWith("W/", StringComparison.Ordinal) ? version[2..] : version;
        return version.Trim('"') == Format(current) ? Result.Ok() : Result.Fail(new PreconditionFailedError(changedMessage));
    }
}
