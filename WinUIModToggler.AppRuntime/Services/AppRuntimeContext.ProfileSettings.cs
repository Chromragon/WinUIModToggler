using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public string? GetGameProfileNameError(string profileId, string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return "Profile name cannot be blank.";

        return _gameProfiles.Value.Any(profile =>
            profile.Settings.ProfileId != profileId &&
            string.Equals(profile.Settings.DisplayName.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
            ? "A game profile with this name already exists."
            : null;
    }

    public void RenameGameProfile(string profileId, string name)
    {
        if (GetGameProfileNameError(profileId, name) is { } error)
            throw new ArgumentException(error, nameof(name));

        var profile = GetGameProfile(profileId);
        var previous = profile.Settings.DisplayName;
        profile.Settings.DisplayName = name.Trim();
        SaveProfileSetting(profile, () => profile.Settings.DisplayName = previous);
    }

    public void SetModsFolder(string profileId, string path)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Directory.Exists(path))
            throw new DirectoryNotFoundException("The selected mods folder is unavailable.");

        var profile = GetGameProfile(profileId);
        var previous = profile.Settings.ModsFolderPath;
        profile.Settings.ModsFolderPath = path;
        SaveProfileSetting(profile, () => profile.Settings.ModsFolderPath = previous);

        if (CurrentGameProfile?.Settings.ProfileId == profileId)
            SelectGameProfile(profile);
    }

    public void SetProfileEnabled(string profileId, bool enabled)
    {
        var profile = GetGameProfile(profileId);
        if (profile.Settings.IsProfileEnabled == enabled)
            return;

        if (enabled && !Directory.Exists(profile.Settings.ModsFolderPath))
            throw new DirectoryNotFoundException("Choose an available mods folder before enabling this profile.");

        profile.Settings.IsProfileEnabled = enabled;
        SaveProfileSetting(profile, () => profile.Settings.IsProfileEnabled = !enabled);

        if (enabled && CurrentGameProfile is null)
            SelectGameProfile(profile);
        else if (!enabled && CurrentGameProfile?.Settings.ProfileId == profileId)
        {
            var next = _gameProfiles.Value.FirstOrDefault(item => item.Settings.IsProfileEnabled);
            if (next is null)
                ClearSelectedGame();
            else
                SelectGameProfile(next);
        }
    }

    public void SetToggleLoaderFile(string profileId, string path)
    {
        var statePath = ModToggleSnapshots.GetStatePath(path);
        if (!File.Exists(statePath))
            throw new FileNotFoundException("Choose an existing d3dx_user.ini file.", statePath);

        var profile = GetGameProfile(profileId);
        var previous = profile.Settings.ToggleLoaderConfigPath;
        profile.Settings.ToggleLoaderConfigPath = statePath;
        SaveProfileSetting(profile, () => profile.Settings.ToggleLoaderConfigPath = previous);
    }

    public void SetModToggleSnapshotsEnabled(string profileId, bool enabled)
    {
        var profile = GetGameProfile(profileId);
        var previous = profile.Settings.KeepModToggleSnapshots;
        if (enabled == previous)
            return;

        if (enabled && ModToggleSnapshots.FindStateFile(profile.Settings) is null)
            throw new InvalidOperationException("Choose d3dx_user.ini to keep in-game toggles.");

        profile.Settings.KeepModToggleSnapshots = enabled;
        SaveProfileSetting(profile, () => profile.Settings.KeepModToggleSnapshots = previous);
    }

    private void SaveProfileSetting(GameProfile profile, Action rollback)
    {
        try
        {
            UserWorkspaceStorage.SaveGameConfigWorkspace(profile);
        }
        catch
        {
            rollback();
            throw;
        }

        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
    }
}
