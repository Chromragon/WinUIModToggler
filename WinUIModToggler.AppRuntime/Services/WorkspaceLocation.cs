using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public static class WorkspaceLocation
{
    private static readonly string HomePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ModToggler");
    private static readonly string DefaultPath = Path.Combine(HomePath, "Workspace");
    private static readonly string LocationFile = Path.Combine(HomePath, "WorkspaceLocation.json");
    private const string LegacyPath = @"C:\Portable Apps\ModTogglerData";
    private const string ProfilesFolder = "Game Profiles";


    public static string CurrentPath { get; private set; } = DefaultPath;

    public static string? Initialize()
    {
        string? warning = null;
        try
        {
            if (File.Exists(LocationFile))
            {
                var saved = UserWorkspaceStorage.LoadJson<WorkspaceLocationSettings>(LocationFile);
                CurrentPath = GetExistingWorkspace(saved.WorkspacePath);
                return null;
            }

            if (!Directory.Exists(DefaultPath) && Directory.Exists(Path.Combine(LegacyPath, ProfilesFolder)))
            {
                CurrentPath = LegacyPath;
                return null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or WorkspaceDataException)
        {
            warning = $"Couldn't open the saved workspace. The default workspace is open instead. {ex.Message}";
        }

        CurrentPath = DefaultPath;
        Directory.CreateDirectory(Path.Combine(DefaultPath, ProfilesFolder));
        return warning;
    }

    internal static string? PrepareChange(string destination, bool move)
    {
        if (SamePath(CurrentPath, destination))
            return null;

        if (move)
        {
            ValidateMoveDestination(destination);
            return MoveWorkspace(destination);
        }

        ValidateWorkspaceData(destination);
        SaveLocation(destination);
        return null;
    }

    public static string ResolveDestination(string pickedPath, bool move)
    {
        string selected = NormalizePath(pickedPath);
        if (!move)
            return GetExistingWorkspace(selected);

        string workspaceName = Path.GetFileName(CurrentPath);
        if (workspaceName.Length == 0 || SamePath(CurrentPath, HomePath) || IsInside(HomePath, CurrentPath))
            throw new IOException("The current workspace is part of a system location and cannot be moved as a folder.");

        string destination = Path.Combine(selected, workspaceName);
        if (!SamePath(CurrentPath, destination))
            ValidateMoveDestination(destination);

        return destination;
    }

    private static void ValidateMoveDestination(string destination)
    {
        if (SamePath(destination, HomePath) || IsInside(HomePath, destination))
            throw new IOException("Choose a location that keeps the workspace separate from its saved location file.");

        if (IsInside(destination, CurrentPath) || IsInside(CurrentPath, destination))
            throw new IOException("Choose a folder outside the current workspace.");

        EnsureStandardDirectoryPath(CurrentPath);
        EnsureStandardDirectoryPath(Path.GetDirectoryName(destination)!);
        if (Path.Exists(destination))
            throw new IOException($"A folder or file already exists at {destination}. Choose a different parent folder. To open a workspace at that location, use Choose Existing Workspace.");
    }

    private static string? MoveWorkspace(string destination)
    {
        string source = CurrentPath;
        var copied = new List<string>();
        foreach (var profile in UserWorkspaceStorage.LoadGameProfiles(source))
        {
            EnsurePathCanStayInPlace(profile.Settings.ModsFolderPath, source);
            EnsurePathCanStayInPlace(profile.Settings.ToggleLoaderConfigPath, source);
        }

        try
        {
            CopyEntry(source, destination, copied);

            ValidateWorkspaceData(destination);
            SaveLocation(destination);
        }
        catch
        {
            // Remove only files and directories successfully created by this move.
            foreach (string entry in copied.AsEnumerable().Reverse())
            {
                try
                {
                    if (Directory.Exists(entry))
                        Directory.Delete(entry);
                    else
                        File.Delete(entry);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            throw;
        }

        // The new copy and its location are durable before the old copies are removed.
        bool hasLeftovers = false;
        foreach (string copy in copied.AsEnumerable().Reverse())
        {
            string original = NormalizePath(Path.Combine(source, Path.GetRelativePath(destination, copy)));
            try
            {
                DeleteOriginalEntry(original, copy);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                hasLeftovers = true;
            }
        }

        return hasLeftovers
            ? $"The workspace moved to {destination}. Some original files remain in {source} because they changed or couldn't be removed."
            : null;
    }

    private static void CopyEntry(string source, string destination, List<string> copied)
    {
        var attributes = File.GetAttributes(source);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException($"The workspace contains a linked item that couldn't be moved safely: {source}");

        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            using var input = File.OpenRead(source);
            DateTime sourceWriteTime = File.GetLastWriteTimeUtc(source);
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
            {
                copied.Add(destination);
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            File.SetLastWriteTimeUtc(destination, sourceWriteTime);
            return;
        }

        // Reserve a new directory without merging into anything created in the meantime.
        if (Path.Exists(destination))
            throw new IOException($"An item already exists at {destination}.");
        Directory.CreateDirectory(destination);
        copied.Add(destination);
        foreach (string child in Directory.EnumerateFileSystemEntries(source))
            CopyEntry(child, Path.Combine(destination, Path.GetFileName(child)), copied);
    }

    private static void DeleteOriginalEntry(string path, string copy)
    {
        EnsureStandardDirectoryPath(Path.GetDirectoryName(path)!);
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException($"The original item is now a link: {path}");

        if (attributes.HasFlag(FileAttributes.Directory))
        {
            if (!Directory.Exists(copy))
                throw new IOException($"The original directory has changed: {path}");
            Directory.Delete(path);
            return;
        }

        var originalFile = new FileInfo(path);
        var copiedFile = new FileInfo(copy);
        if (!copiedFile.Exists || originalFile.Length != copiedFile.Length ||
            originalFile.LastWriteTimeUtc != copiedFile.LastWriteTimeUtc)
        {
            throw new IOException($"The original file has changed: {path}");
        }
        File.Delete(path);
    }

    private static void EnsurePathCanStayInPlace(string? configuredPath, string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath) || !Path.IsPathFullyQualified(configuredPath))
            return;

        string path = NormalizePath(configuredPath);
        if (SamePath(path, workspacePath) || IsInside(path, workspacePath))
            throw new IOException($"A game profile uses files inside the workspace at {path}. Move those files outside the workspace before moving it.");
    }

    private static void ValidateWorkspaceData(string path)
    {
        var profiles = UserWorkspaceStorage.LoadGameProfiles(path);
        _ = UserWorkspaceStorage.LoadAppPreferences(path);
        foreach (var profile in profiles)
        {
            _ = UserWorkspaceStorage.LoadPresets(profile.Settings.ProfileId, path);
            _ = UserWorkspaceStorage.LoadMixState(profile.Settings.ProfileId, path);
        }
    }

    private static void SaveLocation(string path)
    {
        Directory.CreateDirectory(HomePath);
        // The running app keeps its original path until it is reloaded.
        UserWorkspaceStorage.SaveJsonAtomically(LocationFile, new WorkspaceLocationSettings(path));
    }

    private static string GetExistingWorkspace(string path)
    {
        path = NormalizePath(path);
        if (SamePath(path, HomePath))
            throw new IOException("Select the workspace folder inside this location.");
        if (!Directory.Exists(Path.Combine(path, ProfilesFolder)))
            throw new IOException($"No Mod Toggler workspace was found at {path}.");

        return path;
    }

    private static void EnsureStandardDirectoryPath(string path)
    {
        for (DirectoryInfo? directory = new(path); directory is not null; directory = directory.Parent)
        {
            if (!directory.Exists)
                throw new DirectoryNotFoundException($"The folder is unavailable: {directory.FullName}");
            if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"Choose a folder outside linked directories: {directory.FullName}");
        }
    }

    private static string NormalizePath(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    private static bool SamePath(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static bool IsInside(string path, string parent) =>
        path.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
}

internal sealed record WorkspaceLocationSettings(string WorkspacePath);
