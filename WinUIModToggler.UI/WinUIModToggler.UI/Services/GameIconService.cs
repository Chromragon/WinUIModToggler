using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.UI.Models;

namespace WinUIModToggler.UI.Services;

public sealed class GameIconService
{
    private readonly Dictionary<string, ImageResource> _cache = [];

    public ImageResource? Get(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var key = NormalizeKey(imagePath);

        if (_cache.TryGetValue(key, out var resource))
            return resource;

        resource = new ImageResource(
            new Uri(imagePath),
            new ImageDecodeOptions { Height = 32 });

        _cache[key] = resource;

        return resource;
    }

    /// <summary>
    /// Invalidates the cached icon belonging to a game profile.
    /// </summary>
    public void InvalidateGameProfile(string? profileFolderPath)
    {
        if (string.IsNullOrWhiteSpace(profileFolderPath))
            return;

        var profilePath = NormalizeKey(profileFolderPath);

        foreach (var key in _cache.Keys.ToList())
        {
            if (IsInsideDirectory(key, profilePath))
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