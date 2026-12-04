using System.Buffers.Binary;
using System.Text;
using NetVips;

namespace Kuraia.Backend.Services.Images;

/// <summary>
/// Tolerant image loader and thumbnail encoder wrapping NetVips:
/// disables strict truncation failures (<c>FailOn.None</c>), falls back to buffer/signature-offset
/// loading when filenames or leading junk confuse libvips, decodes uncompressed BMPs in C#,
/// and emits clear diagnostics for non-image payloads (0-byte, HTML, ZIP, MP4/MOV).
/// </summary>
public static class ResilientVipsLoader
{
    private const int MaxBufferFallbackBytes = 64 * 1024 * 1024;
    private const int HeaderInspectBytes = 4096;
    private const int MaxBmpDimension = 32768;
    private const long MaxBmpPixelBytes = 256_000_000;

    private static readonly string[] Mp4Brands =
    [
        "isom", "iso2", "mp41", "mp42", "M4V ", "qt  ", "avc1", "3gp4", "3gp5", "dash"
    ];

    /// <summary>
    /// Loads an image tolerantly with <see cref="Enums.FailOn.None"/> and format/container fallbacks.
    /// </summary>
    public static Image LoadImage(string sourcePath, Enums.Access access = Enums.Access.Sequential)
    {
        try
        {
            return Image.NewFromFile(sourcePath, access: access, failOn: Enums.FailOn.None);
        }
        catch (VipsException originalEx)
        {
            return LoadWithFallback(sourcePath, access, originalEx);
        }
    }

    /// <summary>
    /// Generates a thumbnail and encodes it into a byte buffer, falling back to full resilient load
    /// when direct <c>Image.Thumbnail</c> + lazy encode fails.
    /// </summary>
    public static byte[] EncodeThumbnailBuffer(
        string sourcePath,
        int maxEdge,
        string targetExtension,
        VOption saveOptions,
        bool flattenWhite = false)
    {
        try
        {
            using var thumb = Image.Thumbnail(sourcePath, maxEdge, size: Enums.Size.Down, failOn: Enums.FailOn.None);
            return EncodePreparedBuffer(thumb, targetExtension, saveOptions, flattenWhite);
        }
        catch (VipsException)
        {
            using var img = LoadImage(sourcePath, Enums.Access.Random);
            using var thumb = img.ThumbnailImage(maxEdge, size: Enums.Size.Down);
            return EncodePreparedBuffer(thumb, targetExtension, saveOptions, flattenWhite);
        }
    }

    private static byte[] EncodePreparedBuffer(
        Image thumb,
        string targetExtension,
        VOption saveOptions,
        bool flattenWhite)
    {
        if (flattenWhite && thumb.HasAlpha())
        {
            using var flattened = thumb.Flatten(background: [255.0, 255.0, 255.0]);
            return flattened.WriteToBuffer(targetExtension, saveOptions);
        }

        return thumb.WriteToBuffer(targetExtension, saveOptions);
    }

    private static Image LoadWithFallback(string sourcePath, Enums.Access access, VipsException originalEx)
    {
        var fileInfo = new FileInfo(sourcePath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException($"Source image not found: {sourcePath}", sourcePath);
        }

        var length = fileInfo.Length;
        if (length == 0)
        {
            throw new InvalidDataException("Empty file (0 bytes).");
        }

        var header = ReadHeaderBytes(sourcePath, (int)Math.Min(length, HeaderInspectBytes));
        DetectNonImagePayload(header);

        if (length <= MaxBufferFallbackBytes)
        {
            var bytes = File.ReadAllBytes(sourcePath);

            if (bytes.Length >= 54 && bytes[0] == 0x42 && bytes[1] == 0x4D)
            {
                var bmp = TryDecodeBmp(bytes);
                if (bmp != null)
                {
                    return bmp;
                }
            }

            try
            {
                return Image.NewFromBuffer(bytes, access: access, failOn: Enums.FailOn.None);
            }
            catch (VipsException)
            {
                // Continue to embedded magic scan.
            }

            var embeddedOffset = FindEmbeddedImageOffset(bytes);
            if (embeddedOffset > 0)
            {
                var slice = bytes.AsSpan(embeddedOffset).ToArray();
                try
                {
                    return Image.NewFromBuffer(slice, access: access, failOn: Enums.FailOn.None);
                }
                catch (VipsException)
                {
                    // Fall through to diagnostic error.
                }
            }
        }

        var previewLen = Math.Min(header.Length, 16);
        var hexPreview = Convert.ToHexString(header.AsSpan(0, previewLen));
        var asciiChars = new char[previewLen];
        for (var i = 0; i < previewLen; i++)
        {
            var b = header[i];
            asciiChars[i] = b >= 0x20 && b <= 0x7E ? (char)b : '.';
        }
        var asciiPreview = new string(asciiChars);

        throw new InvalidDataException(
            $"Unsupported or corrupt image file ({length} bytes, header: {hexPreview} / '{asciiPreview}'). {originalEx.Message}",
            originalEx);
    }

    private static byte[] ReadHeaderBytes(string sourcePath, int count)
    {
        var buffer = new byte[count];
        using var fs = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var read = 0;
        while (read < count)
        {
            var n = fs.Read(buffer, read, count - read);
            if (n == 0)
            {
                break;
            }
            read += n;
        }
        return read == count ? buffer : buffer[..read];
    }

    private static void DetectNonImagePayload(byte[] header)
    {
        if (header.Length >= 4 &&
            header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
        {
            throw new InvalidDataException("Not a static image: file is a ZIP archive (e.g. Pixiv ugoira).");
        }

        if (header.Length >= 12 &&
            header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p')
        {
            var brand = Encoding.ASCII.GetString(header, 8, 4);
            if (Array.IndexOf(Mp4Brands, brand) >= 0)
            {
                throw new InvalidDataException("Not a static image: file is a video container (MP4/MOV).");
            }
        }

        var span = header.AsSpan();
        // Strip UTF-8 BOM if present.
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
        {
            span = span[3..];
        }

        var idx = 0;
        while (idx < span.Length && (span[idx] == (byte)' ' || span[idx] == (byte)'\t' || span[idx] == (byte)'\r' || span[idx] == (byte)'\n'))
        {
            idx++;
        }

        if (idx >= span.Length)
        {
            return;
        }

        var trimmed = span[idx..];
        if (StartsWithAsciiIgnoreCase(trimmed, "<!DOCTYPE") ||
            StartsWithAsciiIgnoreCase(trimmed, "<html") ||
            StartsWithAsciiIgnoreCase(trimmed, "<?xml"))
        {
            throw new InvalidDataException("Not an image: file contains HTML/XML/JSON text (likely a failed or blocked download).");
        }

        if (trimmed[0] == (byte)'{')
        {
            var jsonCheckIdx = 1;
            while (jsonCheckIdx < trimmed.Length &&
                   (trimmed[jsonCheckIdx] == (byte)' ' || trimmed[jsonCheckIdx] == (byte)'\t' ||
                    trimmed[jsonCheckIdx] == (byte)'\r' || trimmed[jsonCheckIdx] == (byte)'\n'))
            {
                jsonCheckIdx++;
            }

            if (jsonCheckIdx < trimmed.Length && trimmed[jsonCheckIdx] == (byte)'"')
            {
                throw new InvalidDataException("Not an image: file contains HTML/XML/JSON text (likely a failed or blocked download).");
            }
        }
    }

    private static bool StartsWithAsciiIgnoreCase(ReadOnlySpan<byte> data, string prefix)
    {
        if (data.Length < prefix.Length)
        {
            return false;
        }

        for (var i = 0; i < prefix.Length; i++)
        {
            var c = data[i];
            if (c >= (byte)'A' && c <= (byte)'Z')
            {
                c = (byte)(c + 32);
            }
            var p = (byte)char.ToLowerInvariant(prefix[i]);
            if (c != p)
            {
                return false;
            }
        }
        return true;
    }

    private static int FindEmbeddedImageOffset(byte[] bytes)
    {
        var limit = Math.Min(bytes.Length, HeaderInspectBytes);
        for (var i = 1; i < limit; i++)
        {
            // JPEG: FF D8 FF
            if (i + 3 <= bytes.Length && bytes[i] == 0xFF && bytes[i + 1] == 0xD8 && bytes[i + 2] == 0xFF)
            {
                return i;
            }

            // PNG: 89 50 4E 47 0D 0A 1A 0A
            if (i + 8 <= bytes.Length &&
                bytes[i] == 0x89 && bytes[i + 1] == 0x50 && bytes[i + 2] == 0x4E && bytes[i + 3] == 0x47 &&
                bytes[i + 4] == 0x0D && bytes[i + 5] == 0x0A && bytes[i + 6] == 0x1A && bytes[i + 7] == 0x0A)
            {
                return i;
            }

            // WebP: RIFF....WEBP
            if (i + 12 <= bytes.Length &&
                bytes[i] == 0x52 && bytes[i + 1] == 0x49 && bytes[i + 2] == 0x46 && bytes[i + 3] == 0x46 &&
                bytes[i + 8] == 0x57 && bytes[i + 9] == 0x45 && bytes[i + 10] == 0x42 && bytes[i + 11] == 0x50)
            {
                return i;
            }

            // GIF: GIF87a or GIF89a
            if (i + 6 <= bytes.Length &&
                bytes[i] == (byte)'G' && bytes[i + 1] == (byte)'I' && bytes[i + 2] == (byte)'F' &&
                bytes[i + 3] == (byte)'8' && (bytes[i + 4] == (byte)'7' || bytes[i + 4] == (byte)'9') &&
                bytes[i + 5] == (byte)'a')
            {
                return i;
            }
        }

        return -1;
    }

    private static Image? TryDecodeBmp(byte[] data)
    {
        if (data.Length < 54 || data[0] != 0x42 || data[1] != 0x4D)
        {
            return null;
        }

        var pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(10, 4));
        var dibHeaderSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(14, 4));
        if (dibHeaderSize < 40 || pixelOffset < 14 + dibHeaderSize)
        {
            return null;
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(18, 4));
        var rawHeight = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(22, 4));
        var topDown = rawHeight < 0;
        var height = rawHeight == int.MinValue ? 0 : Math.Abs(rawHeight);
        var planes = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(26, 2));
        var bpp = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(28, 2));
        var compression = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(30, 4));

        if (planes != 1 || width <= 0 || height <= 0 || width > MaxBmpDimension || height > MaxBmpDimension)
        {
            return null;
        }

        if (compression is not (0 or 3))
        {
            return null;
        }

        if (bpp is not (8 or 24 or 32))
        {
            return null;
        }

        var rowStride = ((long)width * bpp + 31) / 32 * 4;
        if (pixelOffset + rowStride * height > data.Length)
        {
            return null;
        }

        var bands = bpp == 32 ? 4 : 3;
        var totalPixelBytes = (long)width * height * bands;
        if (totalPixelBytes > MaxBmpPixelBytes)
        {
            return null;
        }

        var pixels = new byte[totalPixelBytes];

        if (bpp == 8)
        {
            var paletteOffset = 14 + dibHeaderSize;
            var colorsUsed = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(46, 4));
            var paletteCount = colorsUsed > 0 ? Math.Min(colorsUsed, 256) : 256;
            if (paletteOffset + paletteCount * 4 > data.Length || paletteOffset + paletteCount * 4 > pixelOffset)
            {
                return null;
            }

            for (var y = 0; y < height; y++)
            {
                var srcRow = topDown ? y : height - 1 - y;
                var srcBase = (int)(pixelOffset + srcRow * rowStride);
                var dstBase = y * width * 3;
                for (var x = 0; x < width; x++)
                {
                    var colorIndex = data[srcBase + x];
                    if (colorIndex >= paletteCount)
                    {
                        colorIndex = 0;
                    }
                    var palIdx = paletteOffset + colorIndex * 4;
                    pixels[dstBase + x * 3] = data[palIdx + 2];
                    pixels[dstBase + x * 3 + 1] = data[palIdx + 1];
                    pixels[dstBase + x * 3 + 2] = data[palIdx];
                }
            }
        }
        else if (bpp == 24)
        {
            for (var y = 0; y < height; y++)
            {
                var srcRow = topDown ? y : height - 1 - y;
                var srcBase = (int)(pixelOffset + srcRow * rowStride);
                var dstBase = y * width * 3;
                for (var x = 0; x < width; x++)
                {
                    var s = srcBase + x * 3;
                    var d = dstBase + x * 3;
                    pixels[d] = data[s + 2];
                    pixels[d + 1] = data[s + 1];
                    pixels[d + 2] = data[s];
                }
            }
        }
        else
        {
            var rMask = 0x00FF0000u;
            var gMask = 0x0000FF00u;
            var bMask = 0x000000FFu;
            var aMask = 0xFF000000u;

            if (compression == 3 && 14 + dibHeaderSize >= 54 && data.Length >= 14 + 40 + 12)
            {
                var maskBase = dibHeaderSize >= 56 ? 14 + 40 : 14 + dibHeaderSize;
                if (maskBase + 12 <= data.Length && maskBase + 12 <= pixelOffset)
                {
                    rMask = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(maskBase, 4));
                    gMask = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(maskBase + 4, 4));
                    bMask = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(maskBase + 8, 4));
                    if (maskBase + 16 <= pixelOffset && dibHeaderSize >= 56)
                    {
                        aMask = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(maskBase + 12, 4));
                    }
                    else
                    {
                        aMask = 0;
                    }
                }
            }

            var hasNonZeroAlpha = false;
            var isStandardBgra = compression == 0 ||
                                 (rMask == 0x00FF0000u && gMask == 0x0000FF00u && bMask == 0x000000FFu &&
                                  (aMask == 0xFF000000u || aMask == 0));

            for (var y = 0; y < height; y++)
            {
                var srcRow = topDown ? y : height - 1 - y;
                var srcBase = (int)(pixelOffset + srcRow * rowStride);
                var dstBase = y * width * 4;
                for (var x = 0; x < width; x++)
                {
                    var s = srcBase + x * 4;
                    var d = dstBase + x * 4;
                    if (isStandardBgra)
                    {
                        var a = compression == 3 && aMask == 0 ? (byte)255 : data[s + 3];
                        if (a != 0)
                        {
                            hasNonZeroAlpha = true;
                        }
                        pixels[d] = data[s + 2];
                        pixels[d + 1] = data[s + 1];
                        pixels[d + 2] = data[s];
                        pixels[d + 3] = a;
                    }
                    else
                    {
                        var px = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(s, 4));
                        var a = aMask == 0 ? (byte)255 : ExtractChannel(px, aMask);
                        if (a != 0)
                        {
                            hasNonZeroAlpha = true;
                        }
                        pixels[d] = ExtractChannel(px, rMask);
                        pixels[d + 1] = ExtractChannel(px, gMask);
                        pixels[d + 2] = ExtractChannel(px, bMask);
                        pixels[d + 3] = a;
                    }
                }
            }

            // Common Windows 32-bit BI_RGB BMP quirk: alpha byte is 0 for every pixel (XRGB).
            if (compression == 0 && !hasNonZeroAlpha)
            {
                for (var i = 3; i < pixels.Length; i += 4)
                {
                    pixels[i] = 255;
                }
            }
        }

        using var mem = Image.NewFromMemoryCopy(pixels, width, height, bands, Enums.BandFormat.Uchar);
        return mem.Copy(interpretation: Enums.Interpretation.Srgb);
    }

    private static byte ExtractChannel(uint pixel, uint mask)
    {
        if (mask == 0)
        {
            return 0;
        }

        var shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
        var shifted = mask >> shift;
        var val = (pixel & mask) >> shift;
        return shifted == 255 ? (byte)val : (byte)Math.Clamp(val * 255 / shifted, 0, 255);
    }
}
