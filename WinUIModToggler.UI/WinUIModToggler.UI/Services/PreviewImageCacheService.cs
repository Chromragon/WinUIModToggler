using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI.Services;

public sealed class PreviewImageCacheService
{
    private readonly AppRuntimeContext _runtime;
    private readonly Dictionary<PreviewCacheKey, (BitmapImage Image, Task<bool> Load)> _cache = [];

    public PreviewImageCacheService(AppRuntimeContext runtime)
    {
        _runtime = runtime;
    }

    public BitmapImage? Get(
        string? imagePath,
        double? viewportWidth = null,
        double? viewportHeight = null) =>
        GetEntry(imagePath, viewportWidth, viewportHeight)?.Image;

    public async Task<BitmapImage?> GetLoadedAsync(string imagePath, double viewportWidth, double viewportHeight)
    {
        var entry = GetEntry(imagePath, viewportWidth, viewportHeight);
        return entry is { } preview && await preview.Load ? preview.Image : null;
    }

    private (BitmapImage Image, Task<bool> Load)? GetEntry(
        string? imagePath,
        double? viewportWidth,
        double? viewportHeight)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var (targetWidth, targetHeight) = ResolveTargetDimensions(viewportWidth, viewportHeight);
        string normalizedPath = NormalizeKey(imagePath);
        var key = new PreviewCacheKey(normalizedPath, targetWidth, targetHeight);

        if (_cache.TryGetValue(key, out var entry))
            return entry;

        var (decodeWidth, decodeHeight) = ResolveDecodeDimensions(imagePath, targetWidth, targetHeight);
        var image = new BitmapImage();

        if (decodeWidth is int width)
            image.DecodePixelWidth = width;

        if (decodeHeight is int height)
            image.DecodePixelHeight = height;

        entry = (image, LoadFromFileAsync(image, imagePath));
        _cache[key] = entry;
        return entry;
    }

    private static async Task<bool> LoadFromFileAsync(BitmapImage image, string imagePath)
    {
        try
        {
            // Open the image before yielding so a rename can complete while WinUI reads the original file.
            using var file = File.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            using var stream = file.AsRandomAccessStream();
            await image.SetSourceAsync(stream);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Couldn't decode preview '{imagePath}': {ex.Message}");
            return false;
        }
    }

    public bool TryRemapMove(
        IReadOnlyList<string> previousPaths,
        IReadOnlyList<string> currentPaths,
        int fromIndex,
        int toIndex)
    {
        if (previousPaths.Count != currentPaths.Count ||
            fromIndex < 0 || fromIndex >= previousPaths.Count ||
            toIndex < 0 || toIndex >= currentPaths.Count)
        {
            return false;
        }

        var sources = previousPaths.Select(NormalizeKey).ToList();
        string movedPath = sources[fromIndex];
        sources.RemoveAt(fromIndex);
        sources.Insert(toIndex, movedPath);

        var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pathMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < sources.Count; index++)
        {
            string destination = NormalizeKey(currentPaths[index]);
            if (!pathMap.TryAdd(sources[index], destination) || !destinations.Add(destination))
                return false;
        }

        var entries = _cache
            .Where(pair => pathMap.ContainsKey(pair.Key.Path) || destinations.Contains(pair.Key.Path))
            .ToArray();

        // Save all entries before changing any of the keys, which may overlap.
        foreach (var pair in entries)
            _cache.Remove(pair.Key);

        foreach (var pair in entries)
        {
            if (pathMap.TryGetValue(pair.Key.Path, out var destination))
                _cache[pair.Key with { Path = destination }] = pair.Value;
        }

        return true;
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
