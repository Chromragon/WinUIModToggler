using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

public enum SectionIconSize
{
    Browse = 32,
    Settings = 40
}

public sealed class SectionIconCacheService
{
    private readonly Dictionary<(string Path, SectionIconSize Size), (long Revision, BitmapImage Image)> _cache = [];
    private readonly AppRuntimeContext _runtime;

    private readonly ImageResizeService _imageResizeService;

    public SectionIconCacheService(ImageResizeService imageResizeService, AppRuntimeContext runtime)
    {
        _imageResizeService = imageResizeService;
        _runtime = runtime;
    }

    public BitmapImage? Get(string? imagePath, SectionIconSize size = SectionIconSize.Settings)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var key = (Path: NormalizeKey(imagePath), Size: size);

        long revision = _runtime.GetSectionIconRevision(key.Path);
        if (_cache.TryGetValue(key, out var entry) && entry.Revision == revision)
            return entry.Image;

        var image = _imageResizeService.CreateIcon(key.Path, (int)size, decodeByHeight: true);
        _cache[key] = (revision, image);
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
