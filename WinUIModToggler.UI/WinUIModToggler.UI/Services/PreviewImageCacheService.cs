using System;
using System.Collections.Generic;
using System.IO;
using WinUIModToggler.UI.Models;

namespace WinUIModToggler.UI.Services;

public sealed class PreviewImageCacheService
{
    private readonly Dictionary<string, ImageResource> _cache = [];

    public ImageResource? Get(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var key = NormalizeKey(imagePath);

        if (_cache.TryGetValue(key, out var resource))
            return resource;

        resource = new ImageResource(new Uri(imagePath), new ImageDecodeOptions { Height = 400 });
        _cache[key] = resource;

        return resource;
    }

    /// <summary>
    /// Removes a cached preview image.
    /// Call this after replacing or deleting a preview image.
    /// </summary>
    public void Invalidate(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return;

        _cache.Remove(NormalizeKey(imagePath));
    }

    public void Clear()
    {
        _cache.Clear();
    }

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
}
