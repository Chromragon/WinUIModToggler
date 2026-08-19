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

    public static string? GetCharacterIconPath(
        string profileFolderPath,
        string characterKey)
    {
        var charactersFolder = Path.Combine(
            profileFolderPath,
            "Assets",
            "Characters");

        return FindImageFile(
            charactersFolder,
            characterKey.ToLowerInvariant());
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