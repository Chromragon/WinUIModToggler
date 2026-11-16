using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinRT;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Mods;

[GeneratedBindableCustomProperty]
public sealed partial class SelectionMixLayerItemViewModel : ObservableObject
{
    public int LayerIndex { get; }
    public MixLayerKind Kind { get; }
    public string PresetId { get; }
    public PresetMixMode? MixMode { get; }
    public string Title { get; }
    public string SummaryText { get; }
    public bool IsRemovable { get; }
    public bool IsPresetLayer => Kind == MixLayerKind.Preset;

    public SelectionMixLayerItemViewModel(SelectionMixLayerSummary model)
    {
        LayerIndex = model.LayerIndex;
        Kind = model.Kind;
        PresetId = model.PresetId;
        MixMode = model.MixMode;
        Title = model.Title;
        SummaryText = model.SummaryText;
        IsRemovable = model.IsRemovable;
    }
}

[GeneratedBindableCustomProperty]
public sealed partial class SelectionPresetItemViewModel : ObservableObject
{
    public string Id { get; }
    public string Name { get; }
    public int ModCount { get; }
    public string ModCountText => ModCount == 1 ? "1 mod" : $"{ModCount} mods";

    public SelectionPresetItemViewModel(ModPreset preset)
    {
        Id = preset.Id;
        Name = preset.Name;
        ModCount = preset.ModNormalizedFolderNames.Count;
    }
}

public sealed partial class SelectionPageViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    private IReadOnlyCollection<ParsedMod> _currentMods = [];
    private GameProfile? _currentProfile;
    private List<SelectionPresetItemViewModel> _allPresets = [];

    public ObservableCollection<ModCardViewModel> Mods { get; } = [];
    public ObservableCollection<SelectionPresetItemViewModel> Presets { get; } = [];
    public ObservableCollection<SelectionMixLayerItemViewModel> MixLayers { get; } = [];

    private readonly Subject<Unit> _contentRefreshed = new();
    public IObservable<Unit> ContentRefreshed => _contentRefreshed.AsObservable();

    private readonly Subject<Unit> _mixLayerAdded = new();
    public IObservable<Unit> MixLayerAdded => _mixLayerAdded.AsObservable();

    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial CardTheme CurrentCardTheme { get; private set; } = null!;

    [ObservableProperty]
    public partial string PresetSearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClearMix))]
    public partial int TotalEnabledCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClearMix))]
    public partial bool HasPresetLayers { get; private set; }

    public bool HasMixLayers => MixLayers.Count > 0;
    public bool CanClearMix => TotalEnabledCount > 0 || HasPresetLayers;
    public bool HasMods => Mods.Count > 0;
    public bool IsEmpty => Mods.Count == 0;
    public bool HasPresets => _allPresets.Count > 0;
    public bool HasNoPresets => _allPresets.Count == 0;

    public SelectionPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.SelectedGameProfile,
                (mods, profile) => (Mods: mods, Profile: profile))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x =>
            {
                bool isProfileChanged = !string.Equals(
                    _currentProfile?.Settings.ProfileId,
                    x.Profile?.Settings.ProfileId,
                    StringComparison.OrdinalIgnoreCase);

                _currentMods = x.Mods;
                _currentProfile = x.Profile;

                if (isProfileChanged)
                {
                    PresetSearchText = string.Empty;
                }

                if (x.Profile is not null)
                {
                    CurrentCardTheme = ResolveCardTheme(x.Profile.Settings.SelectedCardThemeId);
                    RefreshSelectionSnapshot();
                    LoadingState = LoadingState.Success;
                }
                else
                {
                    ClearSelection();
                }
            });

        _runtime.Presets
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncPresets);

        _runtime.MixSnapshot
            .ObserveOnUI(_uiScheduler)
            .Subscribe(SyncMixSnapshot);

        _runtime.CardThemes
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ => RefreshActiveCardTheme());

        _runtime.ModStatesChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ =>
            {
                foreach (var modVm in Mods)
                {
                    modVm.RefreshState();
                }
            });
    }

    public void OnPageEntered()
    {
        if (_currentProfile is not null)
        {
            RefreshSelectionSnapshot();
        }
    }

    public void RefreshSelectionSnapshot()
    {
        Mods.Clear();

        if (_currentProfile is null)
        {
            NotifyModCountProperties();
            _contentRefreshed.OnNext(Unit.Default);
            return;
        }

        var enabledMods = _runtime.ResolveMods(
                _currentMods.Where(m => !m.IsDisabled),
                _currentProfile)
            .OrderBy(x => x.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.TargetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Mod.ModName, StringComparer.OrdinalIgnoreCase);

        foreach (var mod in enabledMods)
        {
            Mods.Add(new ModCardViewModel(
                mod,
                _runtime,
                onToggleRequested: ToggleModAsync,
                cardTheme: CurrentCardTheme)
            {
                IsInBrowsePage = false
            });
        }

        NotifyModCountProperties();
        _contentRefreshed.OnNext(Unit.Default);
    }

    public async Task ApplyPresetAsync(string presetId, PresetMixMode mode)
    {
        await _runtime.ApplyPresetToMixAsync(presetId, mode);
        RefreshSelectionSnapshot();
    }

    public async Task RemoveMixLayerAsync(int layerIndex)
    {
        await _runtime.RemoveMixLayerAsync(layerIndex);
        RefreshSelectionSnapshot();
    }

    public async Task ClearMixAndDisableAllAsync()
    {
        await _runtime.ClearMixAndDisableAllAsync();
        RefreshSelectionSnapshot();
    }

    partial void OnPresetSearchTextChanged(string value)
    {
        ApplyPresetFilter();
    }

    private Task ToggleModAsync(ModCardViewModel targetCard)
    {
        return _runtime.ToggleModWithConflictsAsync(targetCard.Model.Mod);
    }

    private void ClearSelection()
    {
        Mods.Clear();
        CurrentCardTheme = null!;
        NotifyModCountProperties();
        LoadingState = LoadingState.Error;
    }

    private void SyncPresets(List<ModPreset> presets)
    {
        _allPresets = presets
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new SelectionPresetItemViewModel(p))
            .ToList();

        ApplyPresetFilter();
        OnPropertyChanged(nameof(HasPresets));
        OnPropertyChanged(nameof(HasNoPresets));
    }

    private void ApplyPresetFilter()
    {
        string query = PresetSearchText.Trim();
        Presets.Clear();

        foreach (var preset in _allPresets)
        {
            if (query.Length == 0 || preset.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                Presets.Add(preset);
            }
        }
    }

    private void SyncMixSnapshot(SelectionMixSnapshot snapshot)
    {
        int previousCount = MixLayers.Count;

        MixLayers.Clear();
        foreach (var layer in snapshot.Layers)
        {
            MixLayers.Add(new SelectionMixLayerItemViewModel(layer));
        }

        TotalEnabledCount = snapshot.TotalEnabledCount;
        HasPresetLayers = snapshot.HasPresetLayers;
        OnPropertyChanged(nameof(HasMixLayers));
        OnPropertyChanged(nameof(CanClearMix));

        if (snapshot.Layers.Count > previousCount && snapshot.Layers.Count > 0)
        {
            _mixLayerAdded.OnNext(Unit.Default);
        }
    }

    private void RefreshActiveCardTheme()
    {
        if (_currentProfile is null)
            return;

        var resolved = ResolveCardTheme(_currentProfile.Settings.SelectedCardThemeId);
        if (ReferenceEquals(resolved, CurrentCardTheme))
            return;

        CurrentCardTheme = resolved;
        foreach (var modVm in Mods)
        {
            modVm.CardTheme = resolved;
        }
    }

    private CardTheme ResolveCardTheme(string? themeId)
    {
        var themes = _runtime.GetCardThemes();
        if (!string.IsNullOrWhiteSpace(themeId) && themes.TryGetValue(themeId, out var theme))
            return theme;

        return _runtime.LoadDefaultCardTheme();
    }

    private void NotifyModCountProperties()
    {
        OnPropertyChanged(nameof(HasMods));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
