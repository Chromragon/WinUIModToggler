using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

public sealed class PreviewDiskCacheService(AppRuntimeContext runtime)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, long> _versionsByProfile = new(StringComparer.OrdinalIgnoreCase);
    private long _nextVersion;
    private long _settingVersion;

    internal bool IsEnabled => runtime.CachePreviewsOnDisk;

    internal Task SetEnabledAsync(bool enabled) => Task.Run(() =>
    {
        lock (_gate)
        {
            if (enabled == IsEnabled)
                return;

            runtime.SetCachePreviewsOnDisk(enabled);
            _settingVersion = ++_nextVersion;
        }
    });

    internal CacheEntry? ResolveEntry(string profileFolder, FileStream source, string path, int width, int height)
    {
        lock (_gate)
        {
            if (!IsEnabled)
                return null;

            try
            {
                if (!DirectoryExists(profileFolder))
                    return null;

                string folder = GetPreviewFolder(profileFolder);
                string legacy = Path.Combine(profileFolder, GameProfile.LegacyPreviewCacheDirectoryName);
                if (!DirectoryExists(folder) && DirectoryExists(legacy))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
                    Directory.Move(legacy, folder);
                }

                // Bump the version if the resize or encoding settings change.
                string identity = FormattableString.Invariant(
                    $"v1|{path.ToUpperInvariant()}|{width}x{height}|{source.Length}|{File.GetLastWriteTimeUtc(source.SafeFileHandle).Ticks}|{File.GetCreationTimeUtc(source.SafeFileHandle).Ticks}");
                string filename = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))) + ".png";
                return new CacheEntry(profileFolder, Path.Combine(folder, filename), GetVersion(profileFolder));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Couldn't check preview disk cache: {ex.Message}");
                return null;
            }
        }
    }

    internal void TryWrite(CacheEntry entry, ReadOnlySpan<byte> png)
    {
        lock (_gate)
        {
            // A clear or settings change invalidates writes already in flight.
            if (!IsEnabled || entry.Version != GetVersion(entry.ProfileFolder))
                return;

            string temporaryPath = Path.ChangeExtension(entry.FilePath, $"{Guid.NewGuid():N}.tmp");
            try
            {
                if (!DirectoryExists(entry.ProfileFolder))
                    return;

                string folder = GetPreviewFolder(entry.ProfileFolder);
                if (!DirectoryExists(folder))
                    Directory.CreateDirectory(folder);

                using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    file.Write(png);

                File.Move(temporaryPath, entry.FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Couldn't save cached preview '{entry.FilePath}': {ex.Message}");
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"Couldn't remove temporary preview '{temporaryPath}': {cleanupError.Message}");
                }
            }
        }
    }

    internal Task<ProfileUsage[]> GetUsageAsync(IReadOnlyList<GameProfile> profiles) =>
        Task.Run(() => profiles.Select(ReadUsage).ToArray());

    internal Task<string[]> ClearAsync(IReadOnlyList<GameProfile> profiles) => Task.Run(() =>
    {
        var failed = new List<string>();
        foreach (var profile in profiles)
        {
            lock (_gate)
            {
                string folder = profile.ProfileFolderPath;
                _versionsByProfile[folder] = ++_nextVersion;
                try
                {
                    var files = GetCacheFiles(folder).ToArray();
                    foreach (var file in files)
                        file.Delete();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"Couldn't clear preview cache for '{folder}': {ex.Message}");
                    failed.Add(profile.Settings.DisplayName);
                }
            }
        }

        return failed.ToArray();
    });

    private ProfileUsage ReadUsage(GameProfile profile)
    {
        lock (_gate)
        {
            try
            {
                var files = GetCacheFiles(profile.ProfileFolderPath).ToArray();
                return new ProfileUsage(profile, files.Sum(file => file.Length), files.Length > 0);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Couldn't measure preview cache for '{profile.ProfileFolderPath}': {ex.Message}");
                return new ProfileUsage(profile, null, false);
            }
        }
    }

    private long GetVersion(string folder) =>
        Math.Max(_settingVersion, _versionsByProfile.GetValueOrDefault(folder));

    private static IEnumerable<FileInfo> GetCacheFiles(string profileFolder)
    {
        if (!DirectoryExists(profileFolder))
            yield break;

        string[] folders = [
            GetPreviewFolder(profileFolder),
            Path.Combine(profileFolder, GameProfile.LegacyPreviewCacheDirectoryName)
        ];
        foreach (string folder in folders)
        {
            if (!DirectoryExists(folder))
                continue;

            // Cache output is flat. Leave other cache types, subdirectories, and linked files alone.
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            }))
            {
                string stem = Path.GetFileNameWithoutExtension(file.Name);
                bool isPng = file.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase);
                bool isTemp = file.Extension.Equals(".tmp", StringComparison.OrdinalIgnoreCase);
                if (((isPng && stem.Length == 64) || (isTemp && stem.Length == 32)) && stem.All(Uri.IsHexDigit))
                    yield return file;
            }
        }
    }

    private static string GetPreviewFolder(string profileFolder)
    {
        string root = Path.Combine(profileFolder, GameProfile.CacheDirectoryName);
        DirectoryExists(root);
        return Path.Combine(root, "previews");
    }

    private static bool DirectoryExists(string folder)
    {
        try
        {
            var attributes = File.GetAttributes(folder);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"The cache path is a link: {folder}");

            return attributes.HasFlag(FileAttributes.Directory);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    internal readonly record struct CacheEntry(string ProfileFolder, string FilePath, long Version);
    internal readonly record struct ProfileUsage(GameProfile Profile, long? Bytes, bool HasFiles);
}
