using System;
using System.IO;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class GameProfileAssets
{
    private static readonly string[] SupportedImageExtensions =
    [
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
        ".bmp"
    ];

    public static string? GetGameProfileIconPath(
        string profileFolderPath)
    {
        var assetsFolder = Path.Combine(
            profileFolderPath,
            "Assets");

        return FindImageFile(
            assetsFolder,
            "GameIcon");
    }

    public static string? GetSectionIconPath(
        string namespaceFolderPath,
        string sectionKey)
    {
        if (string.IsNullOrWhiteSpace(namespaceFolderPath)
            || string.IsNullOrWhiteSpace(sectionKey))
        {
            return null;
        }

        var assetsFolder = Path.Combine(
            namespaceFolderPath,
            "Assets");

        return FindImageFile(
            assetsFolder,
            sectionKey.ToLowerInvariant());
    }

    public static void SaveSectionIcon(
        string namespaceFolderPath,
        string sectionKey,
        string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(namespaceFolderPath)
            || string.IsNullOrWhiteSpace(sectionKey)
            || !File.Exists(sourceFilePath))
        {
            return;
        }

        var assetsFolder = Path.Combine(
            namespaceFolderPath,
            "Assets");

        var extension = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        var destinationPath = Path.Combine(
            assetsFolder,
            sectionKey.ToLowerInvariant() + extension);

        if (string.Equals(Path.GetFullPath(sourceFilePath), Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
            return;

        Directory.CreateDirectory(assetsFolder);
        DeleteSectionIcon(namespaceFolderPath, sectionKey);
        File.Copy(sourceFilePath, destinationPath, overwrite: true);
    }

    public static void DeleteSectionIcon(
        string namespaceFolderPath,
        string sectionKey)
    {
        if (string.IsNullOrWhiteSpace(namespaceFolderPath)
            || string.IsNullOrWhiteSpace(sectionKey))
        {
            return;
        }

        var assetsFolder = Path.Combine(
            namespaceFolderPath,
            "Assets");

        if (!Directory.Exists(assetsFolder))
            return;

        foreach (var extension in SupportedImageExtensions)
        {
            var path = Path.Combine(
                assetsFolder,
                sectionKey.ToLowerInvariant() + extension);

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static string? FindImageFile(
        string directory,
        string fileNameWithoutExtension)
    {
        if (!Directory.Exists(directory))
            return null;

        foreach (var extension in SupportedImageExtensions)
        {
            var path = Path.Combine(
                directory,
                fileNameWithoutExtension + extension);

            if (File.Exists(path))
                return path;
        }

        return null;
    }
}
