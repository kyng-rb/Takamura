namespace Takamura.Application.Tests;

/// <summary>The smallest files that start like each kind of image.</summary>
public static class TestImages
{
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 4, 5];

    public static readonly byte[] WebP = [.. "RIFF"u8, 9, 9, 9, 9, .. "WEBP"u8, 6];

    public static byte[] JpegOf(int size)
    {
        var content = new byte[size];
        Jpeg.CopyTo(content, 0);
        return content;
    }
}
