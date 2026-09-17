using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Services;

public sealed class CardStyleService
{
    private const uint FR_PRIVATE = 0x10;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string name, uint fl, nint pdv);

    // Cache font URIs by absolute font path
    private readonly ConcurrentDictionary<string, FontFamily> _fontCache = new(StringComparer.OrdinalIgnoreCase);

    // Cache parsed raw XAML blocks with injected font resources by style key + file path
    private readonly ConcurrentDictionary<string, string> _xamlCache = new(StringComparer.OrdinalIgnoreCase);

    public FrameworkElement LoadLayer(string xamlPath, CardStyle? style)
    {
        if (string.IsNullOrWhiteSpace(xamlPath))
            throw new ArgumentException("XAML path cannot be null or empty.", nameof(xamlPath));

        string fullXamlPath = Path.IsPathRooted(xamlPath)
            ? xamlPath
            : Path.Combine(AppContext.BaseDirectory, xamlPath.TrimStart('/', '\\'));

        if (!File.Exists(fullXamlPath))
            throw new FileNotFoundException($"Card style layer file not found: {fullXamlPath}");

        string styleName = style?.DisplayName ?? "Default";
        string cacheKey = $"{styleName}::{fullXamlPath}";

        string processedXaml = _xamlCache.GetOrAdd(cacheKey, _ =>
        {
            string rawXaml = File.ReadAllText(fullXamlPath);

            // Inject all declared fonts dynamically into <Grid.Resources>
            if (style?.Fonts != null && style.Fonts.Count > 0)
            {
                var fontResources = new StringBuilder("\n    <Grid.Resources>\n");

                foreach (var (fontKey, fontPath) in style.Fonts)
                {
                    if (string.IsNullOrWhiteSpace(fontPath))
                        continue;

                    FontFamily fontFamily = GetOrLoadFont(fontPath);

                    // Use the dictionary key if present; otherwise fallback to file name
                    string xamlKey = !string.IsNullOrWhiteSpace(fontKey) && !fontKey.Equals("font", StringComparison.OrdinalIgnoreCase)
                        ? fontKey
                        : Path.GetFileNameWithoutExtension(fontPath);

                    fontResources.AppendLine($"        <FontFamily x:Key=\"{xamlKey}\">{fontFamily.Source}</FontFamily>");
                }

                fontResources.AppendLine("    </Grid.Resources>");

                int insertIndex = rawXaml.IndexOf('>') + 1;
                if (insertIndex > 0)
                {
                    rawXaml = rawXaml.Insert(insertIndex, fontResources.ToString());
                }
            }

            return rawXaml;
        });

        return (FrameworkElement)XamlReader.Load(processedXaml);
    }


    public FontFamily GetOrLoadFont(string fontPath)
    {
        if (string.IsNullOrWhiteSpace(fontPath))
            throw new ArgumentException("Font path cannot be null or empty.", nameof(fontPath));

        string fullDiskPath = Path.IsPathRooted(fontPath)
            ? fontPath
            : Path.Combine(AppContext.BaseDirectory, fontPath.TrimStart('/', '\\'));

        return _fontCache.GetOrAdd(fullDiskPath, keyPath =>
        {
            if (!File.Exists(keyPath))
                throw new FileNotFoundException($"Font file not found: {keyPath}");

            // 1. Extract Font Family Name from header
            string familyName = FontHeaderReader.GetFontFamilyName(keyPath)
                ?? throw new InvalidOperationException($"Failed to parse font family name from file header: {keyPath}");

            // 2. Register process-private font in Windows GDI
            _ = AddFontResourceEx(keyPath, FR_PRIVATE, 0);

            // 3. Format WinUI 3 URI
            string fontUri = Path.IsPathRooted(fontPath)
                ? $"file:///{keyPath.Replace('\\', '/')}#{familyName}"
                : $"ms-appx:///{fontPath.Replace('\\', '/').TrimStart('/')}#{familyName}";

            return new FontFamily(fontUri);
        });
    }
}

internal static class FontHeaderReader
{
    public static string? GetFontFamilyName(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        try
        {
            using var stream = File.OpenRead(filePath);
            using var reader = new BinaryReader(stream);

            uint sfntVersion = ReadUInt32BE(reader);
            ushort numTables = ReadUInt16BE(reader);
            reader.BaseStream.Seek(6, SeekOrigin.Current);

            uint nameTableOffset = 0;
            for (int i = 0; i < numTables; i++)
            {
                uint tag = ReadUInt32BE(reader);
                uint checkSum = ReadUInt32BE(reader);
                uint offset = ReadUInt32BE(reader);
                uint length = ReadUInt32BE(reader);

                if (tag == 0x6E616D65) // 'name' table
                {
                    nameTableOffset = offset;
                    break;
                }
            }

            if (nameTableOffset == 0)
                return null;

            stream.Seek(nameTableOffset, SeekOrigin.Begin);
            ushort format = ReadUInt16BE(reader);
            ushort count = ReadUInt16BE(reader);
            ushort stringOffset = ReadUInt16BE(reader);

            long storageOffset = nameTableOffset + stringOffset;
            string? fallbackName = null;

            for (int i = 0; i < count; i++)
            {
                ushort platformID = ReadUInt16BE(reader);
                ushort encodingID = ReadUInt16BE(reader);
                ushort languageID = ReadUInt16BE(reader);
                ushort nameID = ReadUInt16BE(reader);
                ushort length = ReadUInt16BE(reader);
                ushort offset = ReadUInt16BE(reader);

                if (nameID == 1) // Font Family Name
                {
                    long currentRecordPos = stream.Position;
                    stream.Seek(storageOffset + offset, SeekOrigin.Begin);
                    byte[] bytes = reader.ReadBytes(length);
                    stream.Seek(currentRecordPos, SeekOrigin.Begin);

                    if (platformID == 3) // Windows
                    {
                        string familyName = Encoding.BigEndianUnicode.GetString(bytes);
                        if (languageID == 0x0409 || fallbackName is null)
                        {
                            return familyName.Trim('\0');
                        }
                    }
                    else if (platformID == 1) // Macintosh
                    {
                        fallbackName = Encoding.ASCII.GetString(bytes).Trim('\0');
                    }
                }
            }

            return fallbackName;
        }
        catch
        {
            return null;
        }
    }

    private static ushort ReadUInt16BE(BinaryReader reader)
    {
        byte[] bytes = reader.ReadBytes(2);
        return (ushort)((bytes[0] << 8) | bytes[1]);
    }

    private static uint ReadUInt32BE(BinaryReader reader)
    {
        byte[] bytes = reader.ReadBytes(4);
        return (uint)((bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]);
    }
}
