using System.Buffers.Binary;
using System.Text;
using FluentAssertions;
using SpocOrbit.Platform.Application.Seo.Links;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-29: natural dimensions are read from the leading bytes of PNG, GIF, JPEG and WebP files; other or incomplete data is unknown, not an error.</summary>
public sealed class ImageDimensionReaderTests
{
    [Theory]
    [InlineData("png")]
    [InlineData("gif")]
    [InlineData("jpeg")]
    [InlineData("webp-vp8")]
    [InlineData("webp-vp8l")]
    [InlineData("webp-vp8x")]
    public void TryRead_SupportedHeader_ReturnsNaturalDimensions(string format)
    {
        var data = format switch
        {
            "png" => Png(400, 300),
            "gif" => Gif(400, 300),
            "jpeg" => Jpeg(400, 300),
            "webp-vp8" => WebPVp8(400, 300),
            "webp-vp8l" => WebPVp8L(400, 300),
            _ => WebPVp8X(400, 300)
        };

        ImageDimensionReader.TryRead(data, out var width, out var height).Should().BeTrue();
        (width, height).Should().Be((400, 300));
    }

    [Fact]
    public void TryRead_UnsupportedOrIncompleteHeader_ReturnsFalse()
    {
        ImageDimensionReader.TryRead(Encoding.UTF8.GetBytes("<svg width=\"400\" height=\"300\"></svg>"), out _, out _).Should().BeFalse();
        ImageDimensionReader.TryRead(Png(400, 300)[..20], out _, out _).Should().BeFalse("the IHDR size fields are cut off");
        ImageDimensionReader.TryRead(Jpeg(400, 300)[..22], out _, out _).Should().BeFalse("the prefix ends before the frame header");
    }

    /// <summary>Signature + IHDR chunk header + width/height.</summary>
    internal static byte[] Png(int width, int height)
    {
        var b = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 }.CopyTo(b, 0);
        "IHDR"u8.CopyTo(b.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(20), (uint)height);
        return b;
    }

    private static byte[] Gif(int width, int height)
    {
        var b = new byte[13];
        "GIF89a"u8.CopyTo(b);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(6), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(8), (ushort)height);
        return b;
    }

    /// <summary>SOI, an APP0 segment (skipped by length), then a baseline SOF0 frame header.</summary>
    private static byte[] Jpeg(int width, int height)
    {
        var b = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        b.AddRange(new byte[14]);
        b.AddRange(new byte[] { 0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width });
        b.AddRange(new byte[10]);
        return b.ToArray();
    }

    private static byte[] WebP(string chunk, int length)
    {
        var b = new byte[length];
        "RIFF"u8.CopyTo(b);
        "WEBP"u8.CopyTo(b.AsSpan(8));
        Encoding.ASCII.GetBytes(chunk).CopyTo(b, 12);
        return b;
    }

    private static byte[] WebPVp8(int width, int height)
    {
        var b = WebP("VP8 ", 30);
        new byte[] { 0x9D, 0x01, 0x2A }.CopyTo(b, 23);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(26), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(28), (ushort)height);
        return b;
    }

    private static byte[] WebPVp8L(int width, int height)
    {
        var b = WebP("VP8L", 25);
        b[20] = 0x2F;
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(21), (uint)((width - 1) | (height - 1) << 14));
        return b;
    }

    private static byte[] WebPVp8X(int width, int height)
    {
        var b = WebP("VP8X", 30);
        (b[24], b[25], b[26]) = ((byte)(width - 1), (byte)((width - 1) >> 8), (byte)((width - 1) >> 16));
        (b[27], b[28], b[29]) = ((byte)(height - 1), (byte)((height - 1) >> 8), (byte)((height - 1) >> 16));
        return b;
    }
}
