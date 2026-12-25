namespace Takamura.Application.Features.BillImages;

/// <summary>What kind of image a file is, by its first bytes: its name and the type a client declares prove nothing.</summary>
internal static class ImageTypes
{
    public static string? Of(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (content.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        return IsWebP(content) ? "image/webp" : null;
    }

    // "RIFF", four bytes with the size, "WEBP".
    private static bool IsWebP(ReadOnlySpan<byte> content) =>
        content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..].StartsWith("WEBP"u8);
}
