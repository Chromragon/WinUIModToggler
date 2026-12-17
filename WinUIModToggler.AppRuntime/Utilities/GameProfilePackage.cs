using System.IO.Compression;
using System.Text;
using System.Text.Json;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class GameProfilePackage
{
    public const string PackageExtension = ".modtoggler";
    public const string PackageFilterName = "ModToggler Profile";

    public static void Export(string profileFolderPath, string destinationFilePath)
    {
        if (!Directory.Exists(profileFolderPath))
        {
            throw new DirectoryNotFoundException($"Profile folder does not exist: {profileFolderPath}");
        }

        string gameProfileJsonPath = Path.Combine(profileFolderPath, "GameProfile.json");
        if (!File.Exists(gameProfileJsonPath))
        {
            throw new FileNotFoundException($"GameProfile.json was not found in: {profileFolderPath}");
        }

        // 1. Read existing settings and sanitize machine-specific properties
        var settings = UserWorkspaceStorage.LoadJson<GameProfileSettings>(gameProfileJsonPath);
        settings.ModsFolderPath = string.Empty;
        settings.ToggleLoaderConfigPath = null;
        settings.IsProfileEnabled = false;

        string sanitizedJson = UserWorkspaceStorage.SerializeJson(settings);

        // 2. Ensure destination directory exists
        string? destDir = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        // 3. Package archive
        try
        {
            using var fileStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var archive = new ZipArchive(fileStream, ZipArchiveMode.Create, leaveOpen: false);

            // Preserve directory structure including any empty directories (e.g. empty Assets/ or Namespaces/)
            var profileDirectories = Directory.GetDirectories(profileFolderPath)
                .Where(path => !IsCacheDirectory(Path.GetFileName(path)))
                .ToArray();
            var directories = profileDirectories.SelectMany(path =>
                Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories).Prepend(path));
            foreach (var directory in directories)
            {
                var relativeDir = Path.GetRelativePath(profileFolderPath, directory).Replace('\\', '/') + "/";
                archive.CreateEntry(relativeDir);
            }

            // Write sanitized GameProfile.json at the archive root
            var rootJsonEntry = archive.CreateEntry("GameProfile.json", CompressionLevel.Optimal);
            using (var entryStream = rootJsonEntry.Open())
            using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
            {
                writer.Write(sanitizedJson);
            }

            // Write all other files into the archive
            var files = Directory.EnumerateFiles(profileFolderPath).Concat(
                profileDirectories.SelectMany(path => Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)));
            foreach (var file in files)
            {
                var relativePath = Path.GetRelativePath(profileFolderPath, file).Replace('\\', '/');
                if (string.Equals(relativePath, "GameProfile.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // Already added sanitized root entry
                }

                archive.CreateEntryFromFile(file, relativePath, CompressionLevel.Optimal);
            }
        }
        catch
        {
            // Clean up incomplete/corrupted file if export fails midway
            try
            {
                if (File.Exists(destinationFilePath))
                {
                    File.Delete(destinationFilePath);
                }
            }
            catch
            {
                // Suppress secondary cleanup exceptions
            }

            throw;
        }
    }

    private static bool IsCacheDirectory(string name) =>
        string.Equals(name, GameProfile.CacheDirectoryName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, GameProfile.LegacyPreviewCacheDirectoryName, StringComparison.OrdinalIgnoreCase);

    public static GameProfileSettings PeekSettings(string packageFilePath)
    {
        using var archive = ZipFile.OpenRead(packageFilePath);
        var entry = FindGameProfileEntry(archive, out _);
        if (entry == null)
        {
            throw new InvalidDataException("The package does not contain a valid GameProfile.json file.");
        }

        using var stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string json = reader.ReadToEnd();

        return JsonSerializer.Deserialize(json, UserWorkspaceStorage.GetJsonTypeInfo<GameProfileSettings>())
            ?? throw new InvalidDataException("GameProfile.json is empty or invalid.");
    }

    public static GameProfileSettings Import(
        string packageFilePath,
        string targetProfileFolderPath,
        IEnumerable<string> existingProfileIds)
    {
        try
        {
            Directory.CreateDirectory(targetProfileFolderPath);

            using (var archive = ZipFile.OpenRead(packageFilePath))
            {
                var jsonEntry = FindGameProfileEntry(archive, out string rootPrefix);
                if (jsonEntry == null)
                {
                    throw new InvalidDataException("The package does not contain a valid GameProfile.json file.");
                }

                foreach (var entry in archive.Entries)
                {
                    if (!string.IsNullOrEmpty(rootPrefix) && !entry.FullName.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var relativePath = string.IsNullOrEmpty(rootPrefix)
                        ? entry.FullName
                        : entry.FullName[rootPrefix.Length..];

                    if (string.IsNullOrWhiteSpace(relativePath))
                    {
                        continue;
                    }

                    var destinationPath = Path.Combine(targetProfileFolderPath, relativePath);
                    var fullDestPath = Path.GetFullPath(destinationPath);
                    var fullTargetPath = Path.GetFullPath(targetProfileFolderPath);

                    if (!fullDestPath.StartsWith(fullTargetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Package contains invalid entry paths.");
                    }

                    if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                    {
                        Directory.CreateDirectory(fullDestPath);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(fullDestPath)!);
                        entry.ExtractToFile(fullDestPath, overwrite: true);
                    }
                }
            }

            // Ensure required folders exist
            Directory.CreateDirectory(Path.Combine(targetProfileFolderPath, "Assets"));
            Directory.CreateDirectory(Path.Combine(targetProfileFolderPath, "Namespaces"));

            // Read, sanitize, and resolve collision for GameProfile.json
            string gameProfileJsonPath = Path.Combine(targetProfileFolderPath, "GameProfile.json");
            var settings = UserWorkspaceStorage.LoadJson<GameProfileSettings>(gameProfileJsonPath);

            var existingIds = new HashSet<string>(existingProfileIds, StringComparer.OrdinalIgnoreCase);
            var uniqueId = SlugHelper.GenerateSlug(
                settings.ProfileId,
                id => !existingIds.Contains(id));

            settings.ProfileId = uniqueId;
            settings.ModsFolderPath = string.Empty;
            settings.ToggleLoaderConfigPath = null;
            settings.IsProfileEnabled = false;

            string sanitizedJson = UserWorkspaceStorage.SerializeJson(settings);
            File.WriteAllText(gameProfileJsonPath, sanitizedJson);

            return settings;
        }
        catch
        {
            try
            {
                if (Directory.Exists(targetProfileFolderPath))
                {
                    Directory.Delete(targetProfileFolderPath, recursive: true);
                }
            }
            catch
            {
                // Suppress secondary cleanup exceptions
            }

            throw;
        }
    }

    private static ZipArchiveEntry? FindGameProfileEntry(ZipArchive archive, out string rootPrefix)
    {
        rootPrefix = string.Empty;

        // 1. Direct flat root
        var entry = archive.GetEntry("GameProfile.json");
        if (entry != null)
        {
            return entry;
        }

        // 2. Wrapped inside a single parent folder (e.g. "Zenless Zone Zero/GameProfile.json")
        var entries = archive.Entries
            .Where(e => e.FullName.EndsWith("/GameProfile.json", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith("\\GameProfile.json", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (entries.Count == 1)
        {
            var match = entries[0];
            rootPrefix = match.FullName[..^"GameProfile.json".Length];
            return match;
        }

        return null;
    }
}
