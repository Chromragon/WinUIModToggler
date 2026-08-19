using System.Text;

namespace WinUIModToggler.AppRuntime.Utilities;

public sealed record ModLinkInfo(
    string ShortcutPath,
    string DisplayName,
    string Url);

public static class ModLinkResolver
{
    public static List<ModLinkInfo> FindLinks(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(folderPath, "*.url")
            .Select(shortcutPath =>
            {
                string? url = ReadShortcutUrl(shortcutPath);

                if (string.IsNullOrWhiteSpace(url))
                {
                    return null;
                }

                return new ModLinkInfo(
                    ShortcutPath: shortcutPath,
                    DisplayName: Path.GetFileNameWithoutExtension(shortcutPath),
                    Url: url);
            })
            .Where(link => link is not null)
            .Cast<ModLinkInfo>()
            .OrderBy(link => link.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static async Task<ModLinkInfo> CreateLink(
    string modFolderPath,
    string displayName,
    string url)
    {
        displayName = displayName.Trim();
        url = NormalizeUrl(url);

        string shortcutPath = Path.Combine(
            modFolderPath,
            $"{displayName}.url");

        if (File.Exists(shortcutPath))
        {
            throw new IOException(
                $"A link named '{displayName}' already exists.");
        }

        await WriteShortcut(
            shortcutPath,
            url);

        return new ModLinkInfo(
            ShortcutPath: shortcutPath,
            DisplayName: displayName,
            Url: url);
    }

    public static async Task<ModLinkInfo> UpdateLink(
    string existingShortcutPath,
    string displayName,
    string url)
    {
        displayName = displayName.Trim();
        url = NormalizeUrl(url);

        if (!File.Exists(existingShortcutPath))
        {
            throw new FileNotFoundException(
                "The link being updated no longer exists.",
                existingShortcutPath);
        }

        string folder = Path.GetDirectoryName(existingShortcutPath)!;
        string currentFileName = Path.GetFileNameWithoutExtension(existingShortcutPath);

        bool isRename = !currentFileName.Equals(
            displayName,
            StringComparison.OrdinalIgnoreCase);

        string shortcutPath = existingShortcutPath;

        if (isRename)
        {
            shortcutPath = Path.Combine(
                folder,
                $"{displayName}.url");

            if (File.Exists(shortcutPath))
            {
                throw new IOException(
                    $"A link named '{displayName}' already exists.");
            }

            File.Move(
                existingShortcutPath,
                shortcutPath);
        }

        await WriteShortcut(
            shortcutPath,
            url);

        return new ModLinkInfo(
            ShortcutPath: shortcutPath,
            DisplayName: displayName,
            Url: url);
    }

    public static Task DeleteLink(string shortcutPath)
    {
        if (!File.Exists(shortcutPath))
        {
            return Task.CompletedTask;
        }

        File.Delete(shortcutPath);

        return Task.CompletedTask;
    }

    private static string NormalizeUrl(string url)
    {
        url = url.Trim();

        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return "https://" + url;
        }

        return url;
    }

    private static async Task WriteShortcut(
        string shortcutPath,
        string url)
    {
        string contents =
$"""
[InternetShortcut]
URL={url}
""";

        await File.WriteAllTextAsync(
            shortcutPath,
            contents,
            Encoding.UTF8);
    }

    private static string? ReadShortcutUrl(string shortcutPath)
    {
        foreach (string line in File.ReadLines(shortcutPath))
        {
            if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
            {
                return line["URL=".Length..].Trim();
            }
        }

        return null;
    }
}