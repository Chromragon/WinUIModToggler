using System;
using System.Buffers.Binary;
using System.IO;

namespace WinUIModToggler.UI.Utilities;

/// <summary>
/// Reads pixel dimensions from image file headers without full bitmap decoding.
/// </summary>
internal static class ImageHeaderReader
{
    public static bool TryGetPixelSize(string filePath, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return false;

        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            Span<byte> header = stackalloc byte[30];
            int read = ReadUpTo(stream, header);
            if (read < 2)
                return false;

            ReadOnlySpan<byte> span = header[..read];

            if (TryReadPng(span, out width, out height))
                return true;

            if (TryReadBmp(span, out width, out height))
                return true;

            if (TryReadWebP(span, out width, out height))
                return true;

            if (span[0] == 0xFF && span[1] == 0xD8)
                return TryReadJpeg(stream, out width, out height);

            return false;
        }
        catch
        {
            width = 0;
            height = 0;
            return false;
        }
    }

    private static bool TryReadPng(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (data.Length < 24 ||
            data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47 ||
            data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A ||
            data[12] != (byte)'I' || data[13] != (byte)'H' || data[14] != (byte)'D' || data[15] != (byte)'R')
        {
            return false;
        }

        width = BinaryPrimitives.ReadInt32BigEndian(data[16..20]);
        height = BinaryPrimitives.ReadInt32BigEndian(data[20..24]);
        return width > 0 && height > 0;
    }

    private static bool TryReadBmp(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (data.Length < 26 || data[0] != (byte)'B' || data[1] != (byte)'M')
            return false;

        int dibSize = BinaryPrimitives.ReadInt32LittleEndian(data[14..18]);
        if (dibSize == 12)
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(data[18..20]);
            height = BinaryPrimitives.ReadUInt16LittleEndian(data[20..22]);
        }
        else if (dibSize >= 40)
        {
            width = BinaryPrimitives.ReadInt32LittleEndian(data[18..22]);
            int rawHeight = BinaryPrimitives.ReadInt32LittleEndian(data[22..26]);
            height = rawHeight == int.MinValue ? 0 : Math.Abs(rawHeight);
        }

        return width > 0 && height > 0;
    }

    private static bool TryReadWebP(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (data.Length < 30 ||
            data[0] != (byte)'R' || data[1] != (byte)'I' || data[2] != (byte)'F' || data[3] != (byte)'F' ||
            data[8] != (byte)'W' || data[9] != (byte)'E' || data[10] != (byte)'B' || data[11] != (byte)'P')
        {
            return false;
        }

        // Lossy VP8 bitstream
        if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)' ')
        {
            if (data[23] == 0x9D && data[24] == 0x01 && data[25] == 0x2A)
            {
                width = BinaryPrimitives.ReadUInt16LittleEndian(data[26..28]) & 0x3FFF;
                height = BinaryPrimitives.ReadUInt16LittleEndian(data[28..30]) & 0x3FFF;
            }
        }
        // Lossless VP8L bitstream
        else if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'L')
        {
            if (data[20] == 0x2F)
            {
                uint packed = BinaryPrimitives.ReadUInt32LittleEndian(data[21..25]);
                width = (int)(packed & 0x3FFF) + 1;
                height = (int)((packed >> 14) & 0x3FFF) + 1;
            }
        }
        // Extended VP8X container
        else if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'X')
        {
            width = (data[24] | (data[25] << 8) | (data[26] << 16)) + 1;
            height = (data[27] | (data[28] << 8) | (data[29] << 16)) + 1;
        }

        return width > 0 && height > 0;
    }

    private static bool TryReadJpeg(Stream stream, out int width, out int height)
    {
        width = 0;
        height = 0;

        stream.Seek(2, SeekOrigin.Begin);
        Span<byte> lenBuf = stackalloc byte[2];
        Span<byte> sofBuf = stackalloc byte[5];

        while (true)
        {
            int b = stream.ReadByte();
            if (b < 0)
                return false;
            if (b != 0xFF)
                continue;

            int marker;
            do
            {
                marker = stream.ReadByte();
                if (marker < 0)
                    return false;
            }
            while (marker == 0xFF);

            if (marker == 0xD9 || marker == 0xDA)
                return false;

            if (marker == 0x00 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                continue;

            if (!TryReadExact(stream, lenBuf))
                return false;

            int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(lenBuf);
            if (segmentLength < 2)
                return false;

            if (IsJpegSofMarker(marker))
            {
                if (segmentLength < 7 || !TryReadExact(stream, sofBuf))
                    return false;

                height = BinaryPrimitives.ReadUInt16BigEndian(sofBuf[1..3]);
                width = BinaryPrimitives.ReadUInt16BigEndian(sofBuf[3..5]);
                return width > 0 && height > 0;
            }

            stream.Seek(segmentLength - 2, SeekOrigin.Current);
        }
    }

    private static bool IsJpegSofMarker(int marker) =>
        marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;

    private static int ReadUpTo(Stream stream, Span<byte> buffer)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int n = stream.Read(buffer[totalRead..]);
            if (n <= 0)
                break;
            totalRead += n;
        }
        return totalRead;
    }

    private static bool TryReadExact(Stream stream, Span<byte> buffer) =>
        ReadUpTo(stream, buffer) == buffer.Length;
}
