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

    private void AddStarterColorPresets()
    {
        if (_preferences.StarterColorPresetsAdded)
            return;

        var existing = _preferences.ColorPresets;
        var names = existing.Select(preset => preset.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ids = existing.Select(preset => preset.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Keep the starters available for this session even if the workspace cannot save.
        _preferences = _preferences with
        {
            ColorPresets = [.. existing, .. StarterColorPresets.All.Where(preset => !ids.Contains(preset.Id) && !names.Contains(preset.Name))],
            StarterColorPresetsAdded = true
        };
        UserWorkspaceStorage.SaveAppPreferences(_preferences);
    }

    public AppColorPreset GetColorPreset(bool isLight)
    {
        var settings = _preferences;
        var id = isLight ? settings.LightColorPresetId : settings.DarkColorPresetId;
        return settings.ColorPresets.FirstOrDefault(preset => preset.Id == id) ?? DefaultColorPreset;
    }

    public void SetColorPreset(bool isLight, string id)
    {
        lock (_preferencesGate)
        {
            if (!GetColorPresets().Any(preset => preset.Id == id))
                throw new InvalidOperationException("This color preset is unavailable.");

            SaveAppPreferences(isLight ? _preferences with { LightColorPresetId = id }
                : _preferences with { DarkColorPresetId = id });
        }
        _colorPresetsChanged.OnNext(Unit.Default);
    }

    public AppColorPreset GetEffectiveColorPreset(bool isLight)
    {
        var id = CurrentGameProfile?.Settings.GetColorPresetOverride(isLight);
        if (id == AppColorPreset.DefaultId)
            return DefaultColorPreset;

        return id is null ? GetColorPreset(isLight)
            : _preferences.ColorPresets.FirstOrDefault(preset => preset.Id == id) ?? GetColorPreset(isLight);
    }

    public void SetProfileColorPreset(string profileId, bool isLight, string? id)
    {
        var profile = GetGameProfile(profileId);
        var settings = profile.Settings;
        var previous = settings.GetColorPresetOverride(isLight);
        if (previous == id)
            return;
        if (id is not null && !GetColorPresets().Any(preset => preset.Id == id))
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

    public void SaveColorPreset(AppColorPreset preset)
    {
        lock (_preferencesGate)
        {
            var name = preset.Name.Trim();
            if (preset.Id == AppColorPreset.DefaultId || name.Length == 0 ||
                GetColorPresets().Any(item => item.Id != preset.Id && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Enter a unique preset name.");

            var presets = _preferences.ColorPresets.ToList();
            int index = presets.FindIndex(item => item.Id == preset.Id);
            if (index >= 0)
                presets[index] = preset with { Name = name };
            else
                presets.Add(preset with { Name = name });
            SaveAppPreferences(_preferences with { ColorPresets = presets.ToArray() });
        }
        _colorPresetsChanged.OnNext(Unit.Default);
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
