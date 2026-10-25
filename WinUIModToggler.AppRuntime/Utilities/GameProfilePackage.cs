using System.IO.Compression;
using System.Text;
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
            var directories = Directory.GetDirectories(profileFolderPath, "*", SearchOption.AllDirectories);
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
            var files = Directory.GetFiles(profileFolderPath, "*", SearchOption.AllDirectories);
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
}
