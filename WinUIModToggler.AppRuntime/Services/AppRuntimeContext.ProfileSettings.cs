using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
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
