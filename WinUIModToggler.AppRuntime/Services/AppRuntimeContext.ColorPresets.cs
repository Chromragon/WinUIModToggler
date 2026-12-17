using System.Reactive;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    private static readonly AppColorPreset DefaultColorPreset = new(AppColorPreset.DefaultId, "Default");
    private readonly Subject<Unit> _colorPresetsChanged = new();

    public IObservable<Unit> ColorPresetsChanged => _colorPresetsChanged;
    public IReadOnlyList<AppColorPreset> GetColorPresets() => [DefaultColorPreset, .. _preferences.ColorPresets];

    public IEnumerable<AppColorPreset> GetColorPresets(bool isLight) =>
        GetColorPresets().Where(preset => preset.IsAvailableIn(isLight));

    private AppColorPreset? FindColorPreset(string? id, bool isLight) => id == AppColorPreset.DefaultId
        ? DefaultColorPreset
        : _preferences.ColorPresets.FirstOrDefault(preset => preset.Id == id && preset.IsAvailableIn(isLight));

    public AppColorPreset GetColorPreset(bool isLight)
    {
        var settings = _preferences;
        var id = isLight ? settings.LightColorPresetId : settings.DarkColorPresetId;
        return FindColorPreset(id, isLight) ?? DefaultColorPreset;
    }

    public void SetColorPreset(bool isLight, string id)
    {
        lock (_preferencesGate)
        {
            if (FindColorPreset(id, isLight) is null)
                throw new InvalidOperationException("This color preset is unavailable.");

            SaveAppPreferences(isLight ? _preferences with { LightColorPresetId = id }
                : _preferences with { DarkColorPresetId = id });
        }
        _colorPresetsChanged.OnNext(Unit.Default);
    }

    public AppColorPreset GetEffectiveColorPreset(bool isLight)
    {
        var id = CurrentGameProfile?.Settings.GetColorPresetOverride(isLight);
        return FindColorPreset(id, isLight) ?? GetColorPreset(isLight);
    }

    public void SetProfileColorPreset(string profileId, bool isLight, string? id)
    {
        var profile = GetGameProfile(profileId);
        var settings = profile.Settings;
        var previous = settings.GetColorPresetOverride(isLight);
        if (previous == id)
            return;
        if (id is not null && FindColorPreset(id, isLight) is null)
            throw new InvalidOperationException("This color preset is unavailable.");

        SetOverride(id);
        try
        {
            UserWorkspaceStorage.SaveGameProfileSettings(profile);
        }
        catch
        {
            SetOverride(previous);
            throw;
        }

        _colorPresetsChanged.OnNext(Unit.Default);

        void SetOverride(string? value)
        {
            if (isLight)
                settings.LightColorPresetId = value;
            else
                settings.DarkColorPresetId = value;
        }
    }

    public (bool AppSettingReset, int ProfilesReset) SaveColorPreset(AppColorPreset preset)
    {
        bool appSettingReset;
        int profilesReset;
        lock (_preferencesGate)
        {
            var name = preset.Name.Trim();
            if (preset.Id == AppColorPreset.DefaultId || name.Length == 0 ||
                GetColorPresets().Any(item => item.Id != preset.Id && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Enter a unique preset name.");
            if (!Enum.IsDefined(preset.Availability))
                throw new InvalidOperationException("Select an app mode for this color preset.");

            var presets = _preferences.ColorPresets.ToList();
            int index = presets.FindIndex(item => item.Id == preset.Id);
            if (index >= 0)
                presets[index] = preset with { Name = name };
            else
                presets.Add(preset with { Name = name });
            bool resetLight = !preset.IsAvailableIn(true) && _preferences.LightColorPresetId == preset.Id;
            bool resetDark = !preset.IsAvailableIn(false) && _preferences.DarkColorPresetId == preset.Id;
            appSettingReset = resetLight || resetDark;
            var preferences = _preferences with
            {
                ColorPresets = presets.ToArray(),
                LightColorPresetId = resetLight ? AppColorPreset.DefaultId : _preferences.LightColorPresetId,
                DarkColorPresetId = resetDark ? AppColorPreset.DefaultId : _preferences.DarkColorPresetId
            };
            profilesReset = SaveColorPresetAndResetOverrides(preset, preferences);
        }
        _colorPresetsChanged.OnNext(Unit.Default);
        return (appSettingReset, profilesReset);
    }

    private int SaveColorPresetAndResetOverrides(AppColorPreset preset, AppPreferences preferences)
    {
        var saved = new Stack<(GameProfile Profile, string? Light, string? Dark)>();
        try
        {
            foreach (var profile in _gameProfiles.Value)
            {
                var settings = profile.Settings;
                string? light = settings.LightColorPresetId;
                string? dark = settings.DarkColorPresetId;
                bool resetLight = light == preset.Id && !preset.IsAvailableIn(true);
                bool resetDark = dark == preset.Id && !preset.IsAvailableIn(false);
                if (!resetLight && !resetDark)
                    continue;

                settings.LightColorPresetId = resetLight ? null : light;
                settings.DarkColorPresetId = resetDark ? null : dark;
                try
                {
                    UserWorkspaceStorage.SaveGameProfileSettings(profile);
                }
                catch
                {
                    settings.LightColorPresetId = light;
                    settings.DarkColorPresetId = dark;
                    throw;
                }
                saved.Push((profile, light, dark));
            }

            SaveAppPreferences(preferences);
            return saved.Count;
        }
        catch (Exception failure)
        {
            var rollbackFailures = new List<Exception>();
            foreach (var (profile, light, dark) in saved)
            {
                profile.Settings.LightColorPresetId = light;
                profile.Settings.DarkColorPresetId = dark;
                try { UserWorkspaceStorage.SaveGameProfileSettings(profile); }
                catch (Exception ex) { rollbackFailures.Add(ex); }
            }

            if (rollbackFailures.Count > 0)
                throw new AggregateException("Couldn't save the preset or restore all profile assignments.",
                    rollbackFailures.Prepend(failure));
            throw;
        }
    }

    public void DeleteColorPreset(string id)
    {
        if (id == AppColorPreset.DefaultId)
            return;

        lock (_preferencesGate)
        {
            SaveAppPreferences(_preferences with
            {
                ColorPresets = _preferences.ColorPresets.Where(preset => preset.Id != id).ToArray(),
                LightColorPresetId = _preferences.LightColorPresetId == id ? AppColorPreset.DefaultId : _preferences.LightColorPresetId,
                DarkColorPresetId = _preferences.DarkColorPresetId == id ? AppColorPreset.DefaultId : _preferences.DarkColorPresetId
            });
        }
        _colorPresetsChanged.OnNext(Unit.Default);
    }
}
