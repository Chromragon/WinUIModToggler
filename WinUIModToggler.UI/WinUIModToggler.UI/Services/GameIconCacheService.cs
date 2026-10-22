using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.UI.Models;

namespace WinUIModToggler.UI.Services;

public enum GameIconSize
{
    Selector = 32,
    ProfileCard = 40
}

public sealed class GameIconCacheService
{
    private readonly Dictionary<(string Path, GameIconSize Size), ImageResource> _cache = [];

    public ImageResource? Get(
        string? imagePath,
        GameIconSize size)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var cacheKey = (
            Path: NormalizeKey(imagePath),
            Size: size);

        if (_cache.TryGetValue(cacheKey, out var resource))
            return resource;

        resource = new ImageResource(
            new Uri(cacheKey.Path),
            new ImageDecodeOptions
            {
                Width = (int)size
            });

        _cache[cacheKey] = resource;

        return resource;
    }

    public void InvalidateGameProfile(string? profileFolderPath)
    {
        if (string.IsNullOrWhiteSpace(profileFolderPath))
            return;

        var profilePath = NormalizeKey(profileFolderPath);

        foreach (var key in _cache.Keys
            .Where(x => IsInsideDirectory(x.Path, profilePath))
            .ToList())
        {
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