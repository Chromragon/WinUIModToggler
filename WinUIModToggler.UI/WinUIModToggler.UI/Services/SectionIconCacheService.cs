using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinUIModToggler.UI.Services;

public sealed class SectionIconCacheService
{
    private readonly Dictionary<string, BitmapImage> _cache = [];

    public BitmapImage? Get(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var key = NormalizeKey(imagePath);

        if (_cache.TryGetValue(key, out var image))
            return image;

        image = new BitmapImage
        {
            DecodePixelHeight = 40,
            UriSource = new Uri(key)
        };

        _cache[key] = image;

        return image;
    }

    /// <summary>
    /// Invalidates the cached icons belonging to a character.
    /// </summary>
    public void InvalidateSectionIcon(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath))
            return;

        var normalizedPath = NormalizeKey(iconPath);

        foreach (var key in _cache.Keys.ToList())
        {
            if (IsInsideDirectory(key, normalizedPath))
            {
                _cache.Remove(key);
                break;
            }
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
