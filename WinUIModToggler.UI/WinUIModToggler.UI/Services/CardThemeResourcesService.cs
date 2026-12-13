using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

/// <summary>
/// Caches shared visual resources (custom fonts, theme image assets, and generated pattern bitmaps)
/// used by <c>ModCard</c> instances across pages.
/// </summary>
public sealed class CardThemeResourcesService : IDisposable
{
    private const string FontCacheDirectory = "CardThemeFonts";
    private const int MaxCachedPatternBitmaps = 16;

    private sealed record CachedFont(long Length, DateTime LastWriteTimeUtc, FontFamily Family);

    private readonly ConcurrentDictionary<string, CachedFont> _fontCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ImageSource> _imageSourceCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, WriteableBitmap> _patternBitmapCache = new();

    private readonly IDisposable _themeSaveSubscription;
    private readonly IDisposable _assetChangeSubscription;

    public CardThemeResourcesService(AppRuntimeContext runtime)
    {
        _themeSaveSubscription = runtime.CardThemeSaved
            .Subscribe(change => InvalidateThemeAssets(change.FolderPath));
        _assetChangeSubscription = runtime.CardThemeAssetChanged
            .Subscribe(change => InvalidateImageCache(change.AssetPath));
    }

    public void Dispose()
    {
        _themeSaveSubscription.Dispose();
        _assetChangeSubscription.Dispose();
    }

    public FontFamily GetOrLoadFont(string fontPath)
    {
        if (string.IsNullOrWhiteSpace(fontPath))
            throw new ArgumentException("Font path cannot be null or empty.", nameof(fontPath));

        bool isPackagedPath = !Path.IsPathRooted(fontPath);
        string relativePath = fontPath.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string fullDiskPath = Path.GetFullPath(isPackagedPath
            ? Path.Combine(AppContext.BaseDirectory, relativePath)
            : fontPath);
        var file = new FileInfo(fullDiskPath);
        long length = file.Length;
        DateTime lastWriteTime = file.LastWriteTimeUtc;

        if (_fontCache.TryGetValue(fullDiskPath, out var cached) &&
            cached.Length == length && cached.LastWriteTimeUtc == lastWriteTime)
        {
            return cached.Family;
        }

        byte[] fontBytes = File.ReadAllBytes(fullDiskPath);
        using var fontStream = new MemoryStream(fontBytes, writable: false);
        string familyName = FontHeaderReader.GetFontFamilyName(fontStream)
            ?? throw new InvalidDataException($"Couldn't read the font family name in '{fullDiskPath}'.");

        string fontUri = isPackagedPath
            ? $"ms-appx:///{relativePath.Replace('\\', '/')}"
            : CacheLocalFont(fullDiskPath, fontBytes);

        var family = new FontFamily($"{fontUri}#{familyName}");
        _fontCache[fullDiskPath] = new CachedFont(length, lastWriteTime, family);
        return family;
    }

    private static string CacheLocalFont(string sourcePath, byte[] fontBytes)
    {
        string folder = Path.Combine(ApplicationData.Current.LocalFolder.Path, FontCacheDirectory);
        Directory.CreateDirectory(folder);

        // A different font at the same source path needs a new URI for WinUI's font cache.
        string hash = Convert.ToHexString(SHA256.HashData(fontBytes));
        string fileName = hash + Path.GetExtension(sourcePath).ToLowerInvariant();
        string cachedPath = Path.Combine(folder, fileName);
        if (!File.Exists(cachedPath))
        {
            string temporaryPath = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllBytes(temporaryPath, fontBytes);
                File.Move(temporaryPath, cachedPath, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }

        return $"ms-appdata:///local/{FontCacheDirectory}/{fileName}";
    }

    /// <summary>
    /// Returns a cached <see cref="ImageSource"/> for a theme image asset (must be called on the UI thread on cache miss).
    /// </summary>
    public ImageSource GetOrLoadImage(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            throw new ArgumentException("Image path cannot be null or empty.", nameof(fullPath));

        string normalizedPath = Path.GetFullPath(fullPath);

        return _imageSourceCache.GetOrAdd(normalizedPath, path =>
        {
            var uri = new Uri(path);
            if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                var svg = new SvgImageSource();
                _ = LoadSvgAsync(svg, path);
                return svg;
            }

            return new BitmapImage
            {
                CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                UriSource = uri
            };
        });
    }

    private static async Task LoadSvgAsync(SvgImageSource image, string path)
    {
        try
        {
            // Load the current file contents even when an SVG has been replaced at the same path.
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var stream = file.AsRandomAccessStream();
            await image.SetSourceAsync(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException)
        {
            System.Diagnostics.Debug.WriteLine($"Could not load theme SVG '{path}': {ex.Message}");
        }
    }

    public void InvalidateImageCache(string? fullPath = null)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            _imageSourceCache.Clear();
            return;
        }

        _imageSourceCache.TryRemove(Path.GetFullPath(fullPath), out _);
    }

    private void InvalidateThemeAssets(string? themeFolderPath)
    {
        if (string.IsNullOrWhiteSpace(themeFolderPath))
            return;

        string normalizedFolder = Path.GetFullPath(themeFolderPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        foreach (string key in _fontCache.Keys)
        {
            if (key.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase))
                _fontCache.TryRemove(key, out _);
        }

        foreach (string key in _imageSourceCache.Keys
            .Where(k => k.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase))
            .ToList())
        {
            _imageSourceCache.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// Returns a cached stripe bitmap (must be called on the UI thread on cache miss).
    /// </summary>
    public WriteableBitmap GetOrCreateStripeBitmap(
        double spacing,
        Color bgColor,
        Color stripeColor,
        CardStripeDirection direction,
        int width = 1024,
        int height = 1024)
    {
        int period = (int)Math.Round(spacing * 2.0);
        if (period < 4) period = 4;

        string cacheKey = $"{direction}_{period}_{bgColor.A:X2}{bgColor.R:X2}{bgColor.G:X2}{bgColor.B:X2}_{stripeColor.A:X2}{stripeColor.R:X2}{stripeColor.G:X2}{stripeColor.B:X2}_{width}_{height}";

        if (_patternBitmapCache.TryGetValue(cacheKey, out var existing))
        {
            return existing;
        }

        // WriteableBitmap expects premultiplied BGRA. Interpolate those channels at stripe edges.
        bgColor = Premultiply(bgColor);
        stripeColor = Premultiply(stripeColor);
        uint[] lut = new uint[period];
        double periodD = period;
        for (int i = 0; i < period; i++)
        {
            double u = i / periodD;
            byte r, g, b, a;
            if (u <= 0.45)
            {
                r = bgColor.R;
                g = bgColor.G;
                b = bgColor.B;
                a = bgColor.A;
            }
            else if (u < 0.50)
            {
                double t = (u - 0.45) / 0.05;
                r = (byte)Math.Clamp(Math.Round(bgColor.R + (stripeColor.R - bgColor.R) * t), 0, 255);
                g = (byte)Math.Clamp(Math.Round(bgColor.G + (stripeColor.G - bgColor.G) * t), 0, 255);
                b = (byte)Math.Clamp(Math.Round(bgColor.B + (stripeColor.B - bgColor.B) * t), 0, 255);
                a = (byte)Math.Clamp(Math.Round(bgColor.A + (stripeColor.A - bgColor.A) * t), 0, 255);
            }
            else if (u <= 0.95)
            {
                r = stripeColor.R;
                g = stripeColor.G;
                b = stripeColor.B;
                a = stripeColor.A;
            }
            else
            {
                double t = (u - 0.95) / 0.05;
                r = (byte)Math.Clamp(Math.Round(stripeColor.R + (bgColor.R - stripeColor.R) * t), 0, 255);
                g = (byte)Math.Clamp(Math.Round(stripeColor.G + (bgColor.G - stripeColor.G) * t), 0, 255);
                b = (byte)Math.Clamp(Math.Round(stripeColor.B + (bgColor.B - bgColor.B) * t), 0, 255);
                a = (byte)Math.Clamp(Math.Round(stripeColor.A + (bgColor.A - bgColor.A) * t), 0, 255);
            }

            lut[i] = (uint)((a << 24) | (r << 16) | (g << 8) | b);
        }

        byte[] pixelBytes = new byte[width * height * 4];
        Span<uint> pixelSpan = MemoryMarshal.Cast<byte, uint>(pixelBytes.AsSpan());
        int dstIdx = 0;
        int columnStep = direction == CardStripeDirection.Horizontal ? 0 : 1;
        for (int y = 0; y < height; y++)
        {
            int rowOffset = y % period;
            int idx = direction switch
            {
                CardStripeDirection.Vertical => 0,
                CardStripeDirection.DiagonalDown => (period - rowOffset) % period,
                _ => rowOffset
            };
            for (int x = 0; x < width; x++)
            {
                pixelSpan[dstIdx++] = lut[idx];
                idx += columnStep;
                if (idx == period) idx = 0;
            }
        }

        var wb = new WriteableBitmap(width, height);
        using (var stream = wb.PixelBuffer.AsStream())
        {
            stream.Write(pixelBytes, 0, pixelBytes.Length);
        }
        wb.Invalidate();

        // Live color and opacity edits can generate a new bitmap on each drag step.
        if (_patternBitmapCache.Count >= MaxCachedPatternBitmaps &&
            _patternBitmapCache.Keys.FirstOrDefault() is { } key)
        {
            _patternBitmapCache.TryRemove(key, out _);
        }
        _patternBitmapCache[cacheKey] = wb;
        return wb;
    }

    private static Color Premultiply(Color color) => Color.FromArgb(
        color.A,
        (byte)((color.R * color.A + 127) / 255),
        (byte)((color.G * color.A + 127) / 255),
        (byte)((color.B * color.A + 127) / 255));

    public void ClearGeneratedGraphics()
    {
        _patternBitmapCache.Clear();
    }
}

internal static class FontHeaderReader
{
    public static string? GetFontFamilyName(Stream stream)
    {
        try
        {
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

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
