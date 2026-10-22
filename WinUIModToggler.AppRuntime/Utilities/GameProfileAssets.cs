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