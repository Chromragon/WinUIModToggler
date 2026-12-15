using System.Diagnostics;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    private readonly object _preferencesGate = new();
    private readonly Subject<Unit> _cardThemeSelectionChanged = new();
    private volatile AppPreferences _preferences = new();
    private volatile bool _isLightMode;

    public bool CachePreviewsOnDisk => _preferences.CachePreviewsOnDisk;
    public IObservable<Unit> CardThemeSelectionChanged => _cardThemeSelectionChanged.AsObservable();

    public AppMode AppMode => Enum.IsDefined(_preferences.AppMode) ? _preferences.AppMode : AppMode.System;
    public AppBackdrop AppBackdrop => Enum.IsDefined(_preferences.AppBackdrop) ? _preferences.AppBackdrop : AppBackdrop.Mica;
    public LaunchWindowSize LaunchWindowSize => _preferences.LaunchWindowSize is { IsValid: true } saved
        ? saved
        : LaunchWindowSize.Default;

    public (bool UseSpecificProfile, string? ProfileId) LaunchGameProfile
    {
        get
        {
            var preferences = _preferences;
            return (preferences.UseSpecificLaunchProfile, preferences.LaunchProfileId);
        }
    }

    public void SetLaunchGameProfile(string? profileId)
    {
        lock (_preferencesGate)
        {
            if (profileId is not null && !_gameProfiles.Value.Any(profile =>
                    profile.Settings.ProfileId == profileId && profile.Settings.IsProfileEnabled))
                throw new InvalidOperationException("Choose an enabled game profile.");

            var updated = _preferences with
            {
                UseSpecificLaunchProfile = profileId is not null,
                LaunchProfileId = profileId ?? _preferences.LaunchProfileId
            };
            if (updated != _preferences)
                SaveAppPreferences(updated);
        }
    }

    private void RememberGameProfile(GameProfile profile)
    {
        lock (_preferencesGate)
        {
            if (profile.Settings.IsProfileEnabled && _preferences.LastUsedProfileId != profile.Settings.ProfileId)
                SaveLaunchProfileHistory(_preferences with { LastUsedProfileId = profile.Settings.ProfileId });
        }
    }

    private void ClearLaunchProfileReferences(string profileId)
    {
        lock (_preferencesGate)
        {
            bool clearSpecific = _preferences.LaunchProfileId == profileId;
            bool clearLastUsed = _preferences.LastUsedProfileId == profileId;
            if (clearSpecific || clearLastUsed)
                SaveLaunchProfileHistory(_preferences with
                {
                    UseSpecificLaunchProfile = _preferences.UseSpecificLaunchProfile && !clearSpecific,
                    LaunchProfileId = clearSpecific ? null : _preferences.LaunchProfileId,
                    LastUsedProfileId = clearLastUsed ? null : _preferences.LastUsedProfileId
                });
        }
    }

    private void SaveLaunchProfileHistory(AppPreferences preferences)
    {
        try
        {
            SaveAppPreferences(preferences);
        }
        catch (Exception ex) when (ex is WorkspaceDataException or IOException or UnauthorizedAccessException)
        {
            _preferences = preferences;
            Debug.WriteLine($"Couldn't save launch profile history: {ex.Message}");
        }
    }

    public void SetLaunchWindowSize(LaunchWindowSize size)
    {
        if (!size.IsValid)
            throw new ArgumentOutOfRangeException(nameof(size));

        lock (_preferencesGate)
        {
            if (_preferences.LaunchWindowSize != size)
                SaveAppPreferences(_preferences with { LaunchWindowSize = size });
        }
    }

    public void SetAppMode(AppMode mode)
    {
        lock (_preferencesGate)
        {
            if (_preferences.AppMode != mode)
                SaveAppPreferences(_preferences with { AppMode = mode });
        }
    }

    public void SetAppBackdrop(AppBackdrop backdrop)
    {
        lock (_preferencesGate)
        {
            if (_preferences.AppBackdrop != backdrop)
                SaveAppPreferences(_preferences with { AppBackdrop = backdrop });
        }
    }

    public void SetCachePreviewsOnDisk(bool enabled)
    {
        lock (_preferencesGate)
        {
            SaveAppPreferences(_preferences with { CachePreviewsOnDisk = enabled });
        }
    }

    public void SetCardThemeMode(bool isLight)
    {
        if (_isLightMode == isLight)
            return;

        _isLightMode = isLight;
        _cardThemeSelectionChanged.OnNext(Unit.Default);
    }

    public void SetGlobalCardTheme(bool isLight, string themeId)
    {
        lock (_preferencesGate)
        {
            var theme = GetGlobalCardTheme(isLight);
            if (string.Equals(theme.Id, themeId, StringComparison.OrdinalIgnoreCase))
                return;

            if (!GetCardThemes().ContainsKey(themeId))
                throw new KeyNotFoundException("The selected card theme is unavailable.");

            var preferences = isLight
                ? _preferences with { LightCardThemeId = themeId }
                : _preferences with { DarkCardThemeId = themeId };
            SaveAppPreferences(preferences);
        }

        _cardThemeSelectionChanged.OnNext(Unit.Default);
    }

    public void SetProfileCardTheme(string profileId, bool isLight, string themeId)
    {
        var profile = GetGameProfile(profileId);
        var settings = profile.Settings;
        if (string.Equals(settings.GetCardThemeOverride(isLight), themeId, StringComparison.OrdinalIgnoreCase))
            return;

        if (themeId.Length > 0 && !GetCardThemes().ContainsKey(themeId))
            throw new KeyNotFoundException("The selected card theme is unavailable.");

        string? previousLight = settings.LightCardThemeId;
        string? previousDark = settings.DarkCardThemeId;
        if (isLight)
            settings.LightCardThemeId = themeId;
        else
            settings.DarkCardThemeId = themeId;

        try
        {
            UserWorkspaceStorage.SaveGameProfileSettings(profile);
        }
        catch
        {
            settings.LightCardThemeId = previousLight;
            settings.DarkCardThemeId = previousDark;
            throw;
        }

        _gameProfiles.OnNext(_gameProfiles.Value.ToList());
        if (ReferenceEquals(CurrentGameProfile, profile) && _isLightMode == isLight)
            _cardThemeSelectionChanged.OnNext(Unit.Default);
    }

    private void SaveAppPreferences(AppPreferences preferences)
    {
        UserWorkspaceStorage.SaveAppPreferences(preferences);
        _preferences = preferences;
    }

    private void LoadAppPreferences()
    {
        try
        {
            _preferences = UserWorkspaceStorage.LoadAppPreferences();
            AddStarterColorPresets();
        }
        catch (Exception ex) when (ex is WorkspaceDataException or IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't load app settings: {ex.Message}");
        }
    }
}
