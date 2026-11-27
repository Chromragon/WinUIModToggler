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
        displayName = ValidateDisplayName(displayName);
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
        displayName = ValidateDisplayName(displayName);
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
            var replacement = await CreateLink(folder, displayName, url);
            shortcutPath = replacement.ShortcutPath;

            try
            {
                File.Delete(existingShortcutPath);
            }
            catch
            {
                File.Delete(shortcutPath);
                throw;
            }
        }
        else
        {
            displayName = currentFileName;
            await WriteShortcut(shortcutPath, url, overwrite: true);
        }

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

    private static string ValidateDisplayName(string displayName)
    {
        displayName = displayName.Trim();
        if (displayName.Length == 0 || displayName.EndsWith('.')
            || displayName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("Enter a valid link name.");
        }

        return displayName;
    }

    private static string NormalizeUrl(string url)
    {
        url = url.Trim();
        string address = url.Contains("://", StringComparison.Ordinal) ? url : "https://" + url;
        if (url.Contains('\r') || url.Contains('\n') || !Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.Host.Length == 0)
        {
            throw new ArgumentException("Enter a valid web address.");
        }

        return uri.AbsoluteUri;
    }

    private static async Task WriteShortcut(string shortcutPath, string url, bool overwrite = false)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(shortcutPath)!, Path.GetRandomFileName());
        try
        {
            await File.WriteAllTextAsync(temporaryPath, $"[InternetShortcut]\r\nURL={url}\r\n", Encoding.UTF8);
            File.Move(temporaryPath, shortcutPath, overwrite);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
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