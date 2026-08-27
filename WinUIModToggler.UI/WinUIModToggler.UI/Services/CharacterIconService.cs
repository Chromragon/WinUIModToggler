using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.UI.Models;

namespace WinUIModToggler.UI.Services;

public sealed class CharacterIconService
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
            new Uri(key),
            new ImageDecodeOptions { Height = 40 });

        _cache[key] = resource;

        return resource;
    }

    /// <summary>
    /// Invalidates the cached icons belonging to a character.
    /// </summary>
    public void InvalidateCharacter(string? characterFolderPath)
    {
        if (string.IsNullOrWhiteSpace(characterFolderPath))
            return;

        var characterPath = NormalizeKey(characterFolderPath);

        foreach (var key in _cache.Keys.ToList())
        {
            if (IsInsideDirectory(key, characterPath))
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
