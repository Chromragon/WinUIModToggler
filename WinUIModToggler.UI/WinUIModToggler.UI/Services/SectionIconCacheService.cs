using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinUIModToggler.UI.Services;

public enum SectionIconSize
{
    Browse = 32,
    Settings = 40
}

public sealed class SectionIconCacheService
{
    private readonly Dictionary<(string Path, SectionIconSize Size), BitmapImage> _cache = [];

    private readonly ImageResizeService _imageResizeService;

    public SectionIconCacheService(ImageResizeService imageResizeService)
    {
        _imageResizeService = imageResizeService;
    }

    public BitmapImage? Get(string? imagePath, SectionIconSize size = SectionIconSize.Settings)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var key = (Path: NormalizeKey(imagePath), Size: size);

        if (_cache.TryGetValue(key, out var image))
            return image;

        image = _imageResizeService.CreateIcon(key.Path, (int)size, decodeByHeight: true);

        _cache[key] = image;

        return image;
    }

    /// <summary>
    /// Invalidates all cached sizes of a section icon.
    /// </summary>
    public void InvalidateSectionIcon(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath))
            return;

        var normalizedPath = NormalizeKey(iconPath);

        foreach (var key in _cache.Keys.ToList())
        {
            if (IsInsideDirectory(key.Path, normalizedPath))
                _cache.Remove(key);
        }
    }

    public void Clear()
    {
        _cache.Clear();
    }

    private static bool IsInsideDirectory(
        string filePath,
        string directoryPath)
    {
        var relativePath = Path.GetRelativePath(
            directoryPath,
            filePath);

        return relativePath != ".." &&
               !relativePath.StartsWith(
                   $"..{Path.DirectorySeparatorChar}",
                   StringComparison.Ordinal);
    }

    private static string NormalizeKey(string path)
    {
        return Path.GetFullPath(path);
    }
}
