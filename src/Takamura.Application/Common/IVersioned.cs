using System.Globalization;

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
}
