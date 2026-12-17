using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static partial class CardThemePackage
{
    public const string PackageExtension = ".zip";
    public const string PackageFilterName = "Zip Archive";

    [GeneratedRegex(@"^(?<stem>.+?)\s*\((?<num>\d+)\)$")]
    private static partial Regex CopySuffixRegex();

    public static string GenerateUniqueCopyName(string? sourceName, IEnumerable<string> existingNames)
    {
        var existingSet = new HashSet<string>(
            existingNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var cleaned = string.IsNullOrWhiteSpace(sourceName) ? "Card Theme" : sourceName.Trim();
        var match = CopySuffixRegex().Match(cleaned);
        var stem = match.Success ? match.Groups["stem"].Value.Trim() : cleaned;
        if (string.IsNullOrWhiteSpace(stem))
        {
            stem = cleaned;
        }

        int copyNumber = 2;
        while (true)
        {
            var candidate = $"{stem} ({copyNumber})";
            if (!existingSet.Contains(candidate))
            {
                return candidate;
            }

            copyNumber++;
        }
    }

    public static string ResolveImportedDisplayName(string? importedName, IEnumerable<string> existingNames)
    {
        var existingSet = new HashSet<string>(
            existingNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var cleaned = string.IsNullOrWhiteSpace(importedName) ? "Imported Card Theme" : importedName.Trim();
        if (!existingSet.Contains(cleaned))
        {
            return cleaned;
        }

        return GenerateUniqueCopyName(cleaned, existingSet);
    }

    public static void Export(string themeFolderPath, string destinationFilePath)
    {
        if (string.IsNullOrWhiteSpace(themeFolderPath) || !Directory.Exists(themeFolderPath))
        {
            throw new DirectoryNotFoundException("The selected card theme folder does not exist.");
        }

        var manifestPath = CardThemeStorage.FindManifestPath(themeFolderPath);
        if (manifestPath is null)
        {
            throw new FileNotFoundException(
                $"The selected card theme is missing {CardThemeStorage.ManifestFileName}.",
                Path.Combine(themeFolderPath, CardThemeStorage.ManifestFileName));
        }

        var tempZipPath = Path.Combine(Path.GetTempPath(), $"cardtheme_export_{Guid.NewGuid():N}{PackageExtension}");
        try
        {
            using (var archive = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
            {
                foreach (var filePath in Directory.EnumerateFiles(themeFolderPath, "*", SearchOption.AllDirectories))
                {
                    var relativePath = Path.GetRelativePath(themeFolderPath, filePath).Replace('\\', '/');
                    if (!CardThemeStorage.IsManifestFileName(relativePath))
                        archive.CreateEntryFromFile(filePath, relativePath, CompressionLevel.Optimal);
                }

                archive.CreateEntryFromFile(manifestPath, CardThemeStorage.ManifestFileName, CompressionLevel.Optimal);
            }

            var destinationDir = Path.GetDirectoryName(destinationFilePath);
            if (!string.IsNullOrWhiteSpace(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            File.Move(tempZipPath, destinationFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempZipPath))
            {
                try { File.Delete(tempZipPath); } catch { /* best-effort temp cleanup */ }
            }
        }
    }

    public static CardTheme PeekManifest(string packageFilePath)
    {
        using var archive = ZipFile.OpenRead(packageFilePath);
        var (manifestEntry, _) = FindManifestEntry(archive);
        return DeserializeManifest(manifestEntry);
    }

    public static CardTheme Import(
        string packageFilePath,
        string targetThemeFolderPath,
        IEnumerable<string> existingThemeIds,
        IEnumerable<string> existingDisplayNames)
    {
        var existingIdSet = new HashSet<string>(
            existingThemeIds.Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);

        try
        {
            using var archive = ZipFile.OpenRead(packageFilePath);
            var (manifestEntry, rootPrefix) = FindManifestEntry(archive);
            var theme = DeserializeManifest(manifestEntry);

            var resolvedDisplayName = ResolveImportedDisplayName(theme.DisplayName, existingDisplayNames);
            var newThemeId = SlugHelper.GenerateSlug(
                resolvedDisplayName,
                proposedId => !existingIdSet.Contains(proposedId));

            Directory.CreateDirectory(targetThemeFolderPath);
            var fullTargetRoot = Path.GetFullPath(targetThemeFolderPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                var normalizedFullName = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (!string.IsNullOrEmpty(rootPrefix))
                {
                    if (!normalizedFullName.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    normalizedFullName = normalizedFullName[rootPrefix.Length..];
                }

                if (string.IsNullOrWhiteSpace(normalizedFullName) || CardThemeStorage.IsManifestFileName(normalizedFullName))
                {
                    continue;
                }

                var destRelativePath = normalizedFullName.Replace('/', Path.DirectorySeparatorChar);
                var fullDestPath = Path.GetFullPath(Path.Combine(targetThemeFolderPath, destRelativePath));
                if (!fullDestPath.StartsWith(fullTargetRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Archive contains an unsafe entry path: '{entry.FullName}'.");
                }

                var destDir = Path.GetDirectoryName(fullDestPath);
                if (!string.IsNullOrWhiteSpace(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                entry.ExtractToFile(fullDestPath, overwrite: true);
            }

            Directory.CreateDirectory(Path.Combine(targetThemeFolderPath, "Assets"));

            theme.FolderPath = targetThemeFolderPath;
            theme.Id = newThemeId;
            theme.DisplayName = resolvedDisplayName;
            CardThemeStorage.Save(theme);

            return CardThemeStorage.LoadFromDirectory(targetThemeFolderPath);
        }
        catch
        {
            if (Directory.Exists(targetThemeFolderPath))
            {
                try { Directory.Delete(targetThemeFolderPath, recursive: true); } catch { /* best-effort rollback */ }
            }

            throw;
        }
    }

    private static (ZipArchiveEntry ManifestEntry, string RootPrefix) FindManifestEntry(ZipArchive archive)
    {
        (ZipArchiveEntry ManifestEntry, string RootPrefix)? legacyManifest = null;
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (normalized.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int nameStart = normalized.IndexOf('/') + 1;
            string name = normalized[nameStart..];
            if (string.Equals(name, CardThemeStorage.ManifestFileName, StringComparison.OrdinalIgnoreCase))
                return (entry, normalized[..nameStart]);

            if (CardThemeStorage.IsManifestFileName(name))
                legacyManifest ??= (entry, normalized[..nameStart]);
        }

        if (legacyManifest is { } manifest)
            return manifest;

        throw new InvalidDataException(
            $"The selected archive does not contain a valid {CardThemeStorage.ManifestFileName} file.");
    }

    private static CardTheme DeserializeManifest(ZipArchiveEntry manifestEntry)
    {
        using var stream = manifestEntry.Open();
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        var theme = JsonSerializer.Deserialize(json, UserWorkspaceStorage.GetJsonTypeInfo<CardTheme>());
        if (theme is null)
        {
            throw new InvalidDataException($"Could not parse {CardThemeStorage.ManifestFileName} from the archive.");
        }

        return theme;
    }
}
