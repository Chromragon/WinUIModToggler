using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

public enum GameIconSize
{
    Selector = 32,
    ProfileCard = 40
}

public sealed class GameIconCacheService
{
    private readonly Dictionary<(string Path, GameIconSize Size), (long Revision, BitmapImage Image)> _cache = [];

    private readonly AppRuntimeContext _runtime;
    private readonly ImageResizeService _imageResizeService;

    public GameIconCacheService(ImageResizeService imageResizeService, AppRuntimeContext runtime)
    {
        _imageResizeService = imageResizeService;
        _runtime = runtime;
    }

    public BitmapImage? Get(
        string? imagePath,
        GameIconSize size)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        var cacheKey = (
            Path: NormalizeKey(imagePath),
            Size: size);

        var revision = _runtime.GetIconRevision(cacheKey.Path);
        if (_cache.TryGetValue(cacheKey, out var entry) && entry.Revision == revision)
            return entry.Image;

        var image = _imageResizeService.CreateIcon(cacheKey.Path, (int)size);

        _cache[cacheKey] = (revision, image);

        return image;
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
