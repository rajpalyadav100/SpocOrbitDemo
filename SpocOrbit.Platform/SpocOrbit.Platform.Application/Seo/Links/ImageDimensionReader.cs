using System.Buffers.Binary;

namespace SpocOrbit.Platform.Application.Seo.Links;

/// <summary>
/// GAP-29: reads an image's natural width and height from the leading bytes of its file (PNG IHDR, GIF logical screen, JPEG SOFn, WebP VP8/VP8L/VP8X).
/// The format is detected from the magic bytes, not the Content-Type. Pure and bounded: every read is checked against the span, the JPEG marker walk only
/// moves forward inside the given bytes, and implausible sizes are rejected. Any other format or an incomplete header returns false (unknown, not an error).
/// </summary>
public static class ImageDimensionReader
{
    /// <summary>Largest width/height accepted (WebP VP8X allows up to 2^24; the other formats are limited to 65,535 here).</summary>
    private const int MaxDimension = 65_535;
    private const int MaxVp8xDimension = 16_777_216;

    private static ReadOnlySpan<byte> PngSignature => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>Returns true and the natural dimensions when <paramref name="data"/> starts with a supported, complete image header.</summary>
    public static bool TryRead(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = height = 0;
        int w, h;
        var max = MaxDimension;

        if (data.Length >= 24 && data[..8].SequenceEqual(PngSignature) && data.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            (w, h) = ((int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(data[16..]), int.MaxValue), (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(data[20..]), int.MaxValue));
        }
        else if (data.Length >= 10 && (data[..6].SequenceEqual("GIF87a"u8) || data[..6].SequenceEqual("GIF89a"u8)))
        {
            (w, h) = (BinaryPrimitives.ReadUInt16LittleEndian(data[6..]), BinaryPrimitives.ReadUInt16LittleEndian(data[8..]));
        }
        else if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xD8)
        {
            if (!TryReadJpeg(data, out w, out h)) return false;
        }
        else if (data.Length >= 16 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            if (!TryReadWebP(data, out w, out h, out max)) return false;
        }
        else
        {
            return false;
        }

        if (w <= 0 || h <= 0 || w > max || h > max) return false;
        (width, height) = (w, h);
        return true;
    }

    private static bool TryReadJpeg(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = height = 0;
        var pos = 2;
        while (pos + 4 <= data.Length)
        {
            if (data[pos] != 0xFF) return false;
            var marker = data[pos + 1];
            if (marker == 0xFF) { pos++; continue; }                                   // fill byte
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7)) { pos += 2; continue; }     // markers without a length
            if (marker is 0xD9 or 0xDA) return false;                                 // end of image / start of scan before any frame header

            var length = BinaryPrimitives.ReadUInt16BigEndian(data[(pos + 2)..]);
            if (length < 2) return false;

            // SOF0..SOF15, except DHT (C4), JPG (C8) and DAC (CC).
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (pos + 9 > data.Length) return false;
                height = BinaryPrimitives.ReadUInt16BigEndian(data[(pos + 5)..]);
                width = BinaryPrimitives.ReadUInt16BigEndian(data[(pos + 7)..]);
                return true;
            }

            pos += 2 + length;
        }

        return false;
    }

    private static bool TryReadWebP(ReadOnlySpan<byte> data, out int width, out int height, out int max)
    {
        width = height = 0;
        max = MaxDimension;
        var chunk = data.Slice(12, 4);

        if (chunk.SequenceEqual("VP8 "u8))
        {
            // Frame tag (3 bytes), start code 9D 01 2A, then 14-bit width/height.
            if (data.Length < 30 || data[23] != 0x9D || data[24] != 0x01 || data[25] != 0x2A) return false;
            width = BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 0x3FFF;
            height = BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 0x3FFF;
            return true;
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            // Signature 0x2F, then 14 bits (width - 1) and 14 bits (height - 1), little-endian bit order.
            if (data.Length < 25 || data[20] != 0x2F) return false;
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
            width = (int)(bits & 0x3FFF) + 1;
            height = (int)((bits >> 14) & 0x3FFF) + 1;
            return true;
        }

        if (chunk.SequenceEqual("VP8X"u8))
        {
            // Flags (4 bytes), then 24-bit (canvas width - 1) and 24-bit (canvas height - 1).
            if (data.Length < 30) return false;
            width = (data[24] | data[25] << 8 | data[26] << 16) + 1;
            height = (data[27] | data[28] << 8 | data[29] << 16) + 1;
            max = MaxVp8xDimension;
            return true;
        }

        return false;
    }
}
