using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed record StartupProblem(string Name, string Path, string Message, string? Detail = null)
{
    public static bool IsDataFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidDataException or WorkspaceDataException;

    public static StartupProblem FromException(string name, string path, Exception exception) =>
        exception is WorkspaceDataException data
            ? new(name, data.Path, data.Message, data.Detail)
            : new(name, path, exception.Message);
}

public enum SettingsRecoveryOption
{
    None,
    CreateDefaults,
    RestoreDefaults
}

public sealed record StartupProfileProblem(string FolderPath, StartupProblem Problem);

public sealed class StartupWorkspace
{
    private StartupWorkspace(string path) => Path = path;

    public string Path { get; }
    public StartupProblem? SettingsProblem { get; private set; }
    public SettingsRecoveryOption SettingsRecovery { get; private set; }
    public IReadOnlyList<StartupProfileProblem> ProfileProblems => _profileProblems;
    public IReadOnlyList<StartupProblem> ThemeProblems => _themeProblems;
    internal bool HasIgnoredProfiles { get; private set; }
    private readonly List<StartupProfileProblem> _profileProblems = [];
    private readonly List<StartupProblem> _themeProblems = [];
    internal AppPreferences Preferences { get; private set; } = new();
    internal List<GameProfile> Profiles { get; } = [];
    internal IReadOnlyDictionary<string, CardTheme> Themes { get; private set; } = null!;

    public static StartupWorkspace Inspect(string workspacePath, IReadOnlySet<string>? ignoredProfileFolders = null)
    {
        var result = new StartupWorkspace(WorkspaceLocation.ResolveDestination(workspacePath, move: false));
        string profilesPath = System.IO.Path.Combine(result.Path, "Game Profiles");
        var profileFolders = Directory.GetDirectories(profilesPath);
        string settingsPath = UserWorkspaceStorage.AppPreferencesPath(result.Path);
        try
        {
            if (UserWorkspaceStorage.LoadAppPreferences(result.Path) is not { } preferences)
            {
                result.SettingsProblem = new StartupProblem("App settings", settingsPath, "AppSettings.json is missing");
                result.SettingsRecovery = SettingsRecoveryOption.CreateDefaults;
                return result;
            }
            result.Preferences = preferences;
        }
        catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
        {
            result.SettingsProblem = ex is WorkspaceDataException data
                ? new StartupProblem("App settings", data.Path, data.Message, data.Detail)
                : new StartupProblem("App settings", settingsPath, "Couldn't read AppSettings.json", ex.Message);
            if (ex is WorkspaceDataException)
                result.SettingsRecovery = SettingsRecoveryOption.RestoreDefaults;
            return result;
        }

        var profiles = new List<GameProfile>();
        foreach (string folder in profileFolders)
        {
            if (ignoredProfileFolders?.Contains(folder) == true)
            {
                result.HasIgnoredProfiles = true;
                continue;
            }

            string displayName = System.IO.Path.GetFileName(folder);
            string dataPath = System.IO.Path.Combine(folder, "GameProfile.json");
            try
            {
                var profile = UserWorkspaceStorage.LoadGameConfigWorkspace(folder);
                if (!string.IsNullOrWhiteSpace(profile.Settings.DisplayName))
                    displayName = profile.Settings.DisplayName;
                string id = profile.Settings.ProfileId;
                string presetsDirectory = UserWorkspaceStorage.GetProfilePresetsDirectory(id, result.Path);
                dataPath = System.IO.Path.Combine(presetsDirectory, "Presets.json");
                _ = UserWorkspaceStorage.LoadPresets(id, result.Path);
                dataPath = System.IO.Path.Combine(presetsDirectory, "MixState.json");
                _ = UserWorkspaceStorage.LoadMixState(id, result.Path);
                profiles.Add(profile);
            }
            catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
            {
                result._profileProblems.Add(new(folder,
                    StartupProblem.FromException(displayName, dataPath, ex)));
            }
        }

        var duplicateIds = profiles.GroupBy(profile => profile.Settings.ProfileId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            if (duplicateIds.Contains(profile.Settings.ProfileId))
            {
                string folder = profile.ProfileFolderPath;
                string name = string.IsNullOrWhiteSpace(profile.Settings.DisplayName)
                    ? System.IO.Path.GetFileName(folder) : profile.Settings.DisplayName;
                result._profileProblems.Add(new(folder, new StartupProblem(name,
                    System.IO.Path.Combine(folder, "GameProfile.json"), "More than one profile uses this ID.")));
            }
            else
            {
                result.Profiles.Add(profile);
            }
        }

        string themesPath = System.IO.Path.Combine(result.Path, "Card Themes");
        result.Themes = CardThemeStorage.LoadAll(themesPath, result._themeProblems.Add);
        return result;
    }

    public string GetProfileFolderForRemoval(StartupProfileProblem problem)
    {
        string profileFolder = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(problem.FolderPath));
        string profilesFolder = System.IO.Path.Combine(Path, "Game Profiles");
        if (!_profileProblems.Contains(problem) ||
            !string.Equals(System.IO.Path.GetDirectoryName(profileFolder), profilesFolder, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("The profile folder is outside this workspace's Game Profiles folder.");
        }

        WorkspaceLocation.EnsureStandardDirectoryPath(profileFolder);
        var modsFolders = Profiles.Select(profile => profile.Settings.ModsFolderPath).ToList();
        try
        {
            var settings = UserWorkspaceStorage.LoadJson<GameProfileSettings>(System.IO.Path.Combine(profileFolder, "GameProfile.json"));
            modsFolders.Add(settings.ModsFolderPath);
        }
        catch (WorkspaceDataException)
        {
            // The failed profile's settings may be the file that couldn't be read.
        }
        foreach (string modsFolder in modsFolders)
        {
            if (string.IsNullOrWhiteSpace(modsFolder) || !System.IO.Path.IsPathFullyQualified(modsFolder))
                continue;

            string relative = System.IO.Path.GetRelativePath(profileFolder, modsFolder);
            if (!System.IO.Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith($"..{System.IO.Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                throw new IOException("A game profile uses a Mods folder inside the profile folder. Move the Mods folder first.");
            }
        }
        return profileFolder;
    }

    public void RecoverSettings()
    {
        string settingsPath = UserWorkspaceStorage.AppPreferencesPath(Path);
        if (SettingsRecovery == SettingsRecoveryOption.CreateDefaults)
        {
            try
            {
                UserWorkspaceStorage.WriteDefaultAppPreferences(Path);
            }
            catch (IOException) when (File.Exists(settingsPath))
            {
                // The settings file was supplied before recovery completed. Inspect it on retry.
            }
            return;
        }

        if (SettingsRecovery != SettingsRecoveryOption.RestoreDefaults)
            throw new InvalidOperationException("App settings cannot be recovered from this error.");

        try
        {
            _ = UserWorkspaceStorage.LoadAppPreferences(Path);
            return;
        }
        catch (WorkspaceDataException)
        {
            string backup = $"{settingsPath}.backup-{Guid.NewGuid():N}";
            File.Copy(settingsPath, backup);
            UserWorkspaceStorage.WriteDefaultAppPreferences(Path, overwrite: true);
        }
    }

}
