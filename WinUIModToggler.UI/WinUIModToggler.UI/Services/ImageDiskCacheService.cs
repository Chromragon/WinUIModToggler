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

public sealed class ImageDiskCacheService(AppRuntimeContext runtime)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, long> _versionsByProfile = new(StringComparer.OrdinalIgnoreCase);
    private long _nextVersion;
    private long _settingVersion;

    internal bool PreviewsEnabled => runtime.CachePreviewsOnDisk;

    internal Task SetPreviewsEnabledAsync(bool enabled) => Task.Run(() =>
    {
        lock (_gate)
        {
            if (enabled == PreviewsEnabled)
                return;

            runtime.SetCachePreviewsOnDisk(enabled);
            _settingVersion = ++_nextVersion;
        }
    });

    internal CacheEntry? ResolvePreviewEntry(string profileFolder, FileStream source, string path, int width, int height)
    {
        lock (_gate)
        {
            if (!PreviewsEnabled)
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
                return new CacheEntry(profileFolder, Path.Combine(folder, filename), GetVersion(profileFolder, isPreview: true), IsPreview: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Couldn't check preview disk cache: {ex.Message}");
                return null;
            }
        }
    }

    internal CacheEntry? ResolveIconEntry(string profileFolder, FileStream source, int pixelSize)
    {
        long version;
        lock (_gate)
            version = GetVersion(profileFolder, isPreview: false);

        try
        {
            string folder = GetIconFolder(profileFolder);
            DirectoryExists(folder);

            // Change the version if the icon resize or encoding settings change.
            string fingerprint = Convert.ToHexString(SHA256.HashData(source));
            string filename = FormattableString.Invariant($"v1-{pixelSize}-{fingerprint}.png");
            string path = Path.Combine(folder, filename);
            return ReadAttributes(path)?.HasFlag(FileAttributes.ReparsePoint) == true
                ? null
                : new CacheEntry(profileFolder, path, version, IsPreview: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't check icon disk cache: {ex.Message}");
            return null;
        }
        finally
        {
            source.Position = 0;
        }
    }

    internal void TryWrite(CacheEntry entry, ReadOnlySpan<byte> png)
    {
        lock (_gate)
        {
            // A clear or settings change invalidates writes already in flight.
            if ((entry.IsPreview && !PreviewsEnabled) || entry.Version != GetVersion(entry.ProfileFolder, entry.IsPreview))
                return;

            string temporaryPath = Path.ChangeExtension(entry.FilePath, $"{Guid.NewGuid():N}.tmp");
            try
            {
                if (!DirectoryExists(entry.ProfileFolder))
                    return;

                string folder = entry.IsPreview ? GetPreviewFolder(entry.ProfileFolder) : GetIconFolder(entry.ProfileFolder);
                if (!DirectoryExists(folder))
                    Directory.CreateDirectory(folder);

                using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    file.Write(png);

                File.Move(temporaryPath, entry.FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Couldn't save cached image '{entry.FilePath}': {ex.Message}");
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"Couldn't remove temporary cached image '{temporaryPath}': {cleanupError.Message}");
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
                    Debug.WriteLine($"Couldn't clear cached images for '{folder}': {ex.Message}");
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
                Debug.WriteLine($"Couldn't measure cached images for '{profile.ProfileFolderPath}': {ex.Message}");
                return new ProfileUsage(profile, null, false);
            }
        }
    }

    private long GetVersion(string folder, bool isPreview) =>
        Math.Max(isPreview ? _settingVersion : 0, _versionsByProfile.GetValueOrDefault(folder));

    private static IEnumerable<FileInfo> GetCacheFiles(string profileFolder)
    {
        if (!DirectoryExists(profileFolder))
            yield break;

        (string Path, bool IsIconFolder)[] folders = [
            (GetPreviewFolder(profileFolder), false),
            (Path.Combine(profileFolder, GameProfile.LegacyPreviewCacheDirectoryName), false),
            (GetIconFolder(profileFolder), true)
        ];
        foreach (var (folder, isIconFolder) in folders)
        {
            if (!DirectoryExists(folder))
                continue;

            // Cache output is flat. Only include generated filenames from each cache folder.
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            }))
            {
                if (IsGeneratedCacheFile(file, isIconFolder))
                    yield return file;
            }
        }
    }

    private static bool IsGeneratedCacheFile(FileInfo file, bool isIconFolder)
    {
        string stem = Path.GetFileNameWithoutExtension(file.Name);
        if (file.Extension.Equals(".tmp", StringComparison.OrdinalIgnoreCase))
        {
            if (IsHex(stem, 32))
                return true;

            int separator = stem.LastIndexOf('.');
            if (separator < 0 || !IsHex(stem[(separator + 1)..], 32))
                return false;
            stem = stem[..separator];
        }
        else if (!file.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!isIconFolder)
            return IsHex(stem, 64);

        var parts = stem.Split('-', 3);
        return parts.Length == 3 && parts[0].Length > 1 && parts[0][0] == 'v' &&
            parts[0][1..].All(char.IsAsciiDigit) && parts[1].Length > 0 && parts[1].All(char.IsAsciiDigit) &&
            IsHex(parts[2], 64);
    }

    private static bool IsHex(string value, int length) => value.Length == length && value.All(Uri.IsHexDigit);

    private static string GetPreviewFolder(string profileFolder) => GetCacheFolder(profileFolder, "previews");

    private static string GetIconFolder(string profileFolder) => GetCacheFolder(profileFolder, "icons");

    private static string GetCacheFolder(string profileFolder, string name)
    {
        string root = Path.Combine(profileFolder, GameProfile.CacheDirectoryName);
        DirectoryExists(root);
        return Path.Combine(root, name);
    }

    private static bool DirectoryExists(string folder)
    {
        var attributes = ReadAttributes(folder);
        if (attributes?.HasFlag(FileAttributes.ReparsePoint) == true)
            throw new IOException($"The cache path is a link: {folder}");

        return attributes?.HasFlag(FileAttributes.Directory) == true;
    }

    private static FileAttributes? ReadAttributes(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    internal readonly record struct CacheEntry(string ProfileFolder, string FilePath, long Version, bool IsPreview);
    internal readonly record struct ProfileUsage(GameProfile Profile, long? Bytes, bool HasFiles);
}
