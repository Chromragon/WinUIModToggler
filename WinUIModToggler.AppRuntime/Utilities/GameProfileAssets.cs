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

    public static void SaveGameProfileIcon(string profileFolderPath, string sourceFilePath) =>
        SaveIcon(Path.Combine(profileFolderPath, "Assets"), "GameIcon", sourceFilePath);

    public static void DeleteGameProfileIcon(string profileFolderPath) =>
        DeleteIcons(Path.Combine(profileFolderPath, "Assets"), "GameIcon");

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

        SaveIcon(Path.Combine(namespaceFolderPath, "Assets"), sectionKey.ToLowerInvariant(), sourceFilePath);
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

        DeleteIcons(Path.Combine(namespaceFolderPath, "Assets"), sectionKey.ToLowerInvariant());
    }

    private static void SaveIcon(string assetsFolder, string name, string sourceFilePath)
    {
        sourceFilePath = Path.GetFullPath(sourceFilePath);
        var extension = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        var destinationPath = Path.GetFullPath(Path.Combine(assetsFolder, name + extension));
        if (string.Equals(sourceFilePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            return;

        if (Array.IndexOf(SupportedImageExtensions, extension) < 0)
            throw new IOException("Choose a supported image file.");

        Directory.CreateDirectory(assetsFolder);
        var stagedPath = Path.Combine(assetsFolder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(sourceFilePath, stagedPath);
            File.Move(stagedPath, destinationPath, overwrite: true);
            DeleteIcons(assetsFolder, name, extension);
        }
        finally
        {
            File.Delete(stagedPath);
        }
    }

    private static void DeleteIcons(string assetsFolder, string name, string? keepExtension = null)
    {
        foreach (var extension in SupportedImageExtensions)
        {
            var path = Path.Combine(assetsFolder, name + extension);
            if (extension != keepExtension && File.Exists(path))
                File.Delete(path);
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
