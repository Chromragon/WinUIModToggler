using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI.Services;

public sealed class PreviewImageCacheService
{
    private readonly AppRuntimeContext _runtime;
    private readonly Dictionary<PreviewCacheKey, BitmapImage> _cache = [];

    public PreviewImageCacheService(AppRuntimeContext runtime)
    {
        _runtime = runtime;
    }

    public BitmapImage? Get(
        string? imagePath,
        double? viewportWidth = null,
        double? viewportHeight = null)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var (targetWidth, targetHeight) = ResolveTargetDimensions(viewportWidth, viewportHeight);
        string normalizedPath = NormalizeKey(imagePath);
        var key = new PreviewCacheKey(normalizedPath, targetWidth, targetHeight);

        if (_cache.TryGetValue(key, out var image))
            return image;

        var (decodeWidth, decodeHeight) = ResolveDecodeDimensions(imagePath, targetWidth, targetHeight);
        image = new BitmapImage();

        if (decodeWidth is int width)
            image.DecodePixelWidth = width;

        if (decodeHeight is int height)
            image.DecodePixelHeight = height;

        image.UriSource = new Uri(imagePath);
        _cache[key] = image;

        return image;
    }

    /// <summary>
    /// Removes all cached preview variants for a given image path.
    /// Call this after replacing or deleting a preview image.
    /// </summary>
    public void Invalidate(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return;

        string normalizedPath = NormalizeKey(imagePath);
        foreach (PreviewCacheKey key in _cache.Keys
            .Where(k => string.Equals(k.Path, normalizedPath, StringComparison.OrdinalIgnoreCase))
            .ToList())
        {
            _cache.Remove(key);
        }
    }

    public void Clear()
    {
        _cache.Clear();
    }

    private (int Width, int Height) ResolveTargetDimensions(
        double? viewportWidth,
        double? viewportHeight)
    {
        bool hasWidth = IsValidDimension(viewportWidth);
        bool hasHeight = IsValidDimension(viewportHeight);

        if (hasWidth && hasHeight)
        {
            return (
                Math.Max(1, (int)Math.Ceiling(viewportWidth!.Value)),
                Math.Max(1, (int)Math.Ceiling(viewportHeight!.Value)));
        }

        var currentStyle = _runtime.GetCurrentCardTheme();
        var (styleWidth, styleHeight) = CardThemeLayoutHelper.ResolveFlipViewDimensions(currentStyle);

        double resolvedWidth = hasWidth ? viewportWidth!.Value : styleWidth;
        double resolvedHeight = hasHeight ? viewportHeight!.Value : styleHeight;

        return (
            Math.Max(1, (int)Math.Ceiling(resolvedWidth)),
            Math.Max(1, (int)Math.Ceiling(resolvedHeight)));
    }

    private static (int? Width, int? Height) ResolveDecodeDimensions(
        string imagePath,
        int targetWidth,
        int targetHeight)
    {
        if (ImageHeaderReader.TryGetPixelSize(imagePath, out int srcWidth, out int srcHeight) &&
            srcWidth > 0 &&
            srcHeight > 0)
        {
            if (srcWidth <= targetWidth && srcHeight <= targetHeight)
                return (null, null);

            // Decode along the axis constraining Stretch.UniformToFill so the other
            // decoded axis still meets or exceeds target bounds without upscaling.
            if (srcWidth * (long)targetHeight >= targetWidth * (long)srcHeight)
                return srcHeight > targetHeight ? (null, targetHeight) : (null, null);

            return srcWidth > targetWidth ? (targetWidth, null) : (null, null);
        }

        return targetHeight >= targetWidth
            ? (null, targetHeight)
            : (targetWidth, null);
    }

    private static bool IsValidDimension(double? value) =>
        value is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0.0;

    private static string NormalizeKey(string path)
    {
        path = Path.GetFullPath(path);

        var directory = Path.GetDirectoryName(path)!;
        var fileName = Path.GetFileName(path);

        var parent = Path.GetDirectoryName(directory)!;
        var modFolder = Path.GetFileName(directory);

        const string disabledPrefix = "DISABLED ";

        if (modFolder.StartsWith(disabledPrefix, StringComparison.Ordinal))
            modFolder = modFolder[disabledPrefix.Length..];

        return Path.Combine(parent, modFolder, fileName);
    }

    private readonly record struct PreviewCacheKey(string Path, int TargetWidth, int TargetHeight)
    {
        public bool Equals(PreviewCacheKey other) =>
            TargetWidth == other.TargetWidth &&
            TargetHeight == other.TargetHeight &&
            string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode() =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(Path),
                TargetWidth,
                TargetHeight);
    }
}
