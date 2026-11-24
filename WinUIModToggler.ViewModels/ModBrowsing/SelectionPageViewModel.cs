using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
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
    public MixLayerKind Kind { get; }
    public Guid LayerId { get; }
    public PresetMixMode? MixMode { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemoveLayerLabel))]
    public partial int LayerIndex { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleWithMode))]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SummaryText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsRemovable { get; private set; }

    public string RemoveLayerLabel => Kind == MixLayerKind.Preset
        ? "Remove preset layer"
        : LayerIndex == 0 ? "Remove manual selection" : "Remove manual changes";
    public bool IsFill => MixMode == PresetMixMode.MergeFill;
    public bool IsOverride => MixMode == PresetMixMode.MergeOverride;
    public string TitleWithMode => MixMode switch
    {
        PresetMixMode.MergeFill => $"{Title} (Fill)",
        PresetMixMode.MergeOverride => $"{Title} (Override)",
        PresetMixMode.Replace => $"{Title} (Replace)",
        _ => Title
    };

    public SelectionMixLayerItemViewModel(SelectionMixLayerSummary model)
    {
        Kind = model.Kind;
        LayerId = model.LayerId;
        MixMode = model.MixMode;
        Update(model);
    }

    internal bool Matches(SelectionMixLayerSummary layer) => LayerId == layer.LayerId;

    internal void Update(SelectionMixLayerSummary model)
    {
        LayerIndex = model.LayerIndex;
        Title = model.Title;
        SummaryText = model.SummaryText;
        IsRemovable = model.IsRemovable;
    }
}

[GeneratedBindableCustomProperty]
public sealed partial class SelectionPresetItemViewModel : ObservableObject
{
    public string Id { get; }
    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        internal set => SetProperty(ref _name, value);
    }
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

    private List<ModCardViewModel> _allMods = [];
    private GameProfile? _currentProfile;
    private List<SelectionPresetItemViewModel> _allPresets = [];
    private CancellationTokenSource? _pendingScrollReset;

    public AdvancedCollectionView Mods { get; }
    public ObservableCollection<SelectionPresetItemViewModel> Presets { get; } = [];
    public ObservableCollection<SelectionMixLayerItemViewModel> MixLayers { get; } = [];

    private readonly Subject<Unit> _contentRefreshed = new();
    public IObservable<Unit> ContentRefreshed => _contentRefreshed.AsObservable();

    private readonly Subject<Unit> _modsFilterRefreshing = new();
    public IObservable<Unit> ModsFilterRefreshing => _modsFilterRefreshing.AsObservable();

    public Func<CancellationToken, Task>? BeforeRemovingMods { get; set; }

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

    [ObservableProperty]
    public partial bool HasNoMixLayers { get; private set; } = true;

    public bool CanClearMix => TotalEnabledCount > 0 || HasPresetLayers;
    public bool HasMods => Mods.Count > 0;
    public bool IsEmpty => Mods.Count == 0;
    public bool HasPresets => _allPresets.Count > 0;
    public bool HasNoPresets => _allPresets.Count == 0;

    public SelectionPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Mods = new AdvancedCollectionView(_allMods)
        {
            Filter = static item => item is ModCardViewModel card && !card.Model.Mod.IsDisabled
        };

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

                _currentProfile = x.Profile;

                if (isProfileChanged)
                {
                    PresetSearchText = string.Empty;
                }

                if (x.Profile is not null)
                {
                    CurrentCardTheme = ResolveCardTheme(x.Profile.Settings.SelectedCardThemeId);
                    RebuildModCards(x.Mods, x.Profile);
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
                foreach (var card in Mods.Cast<ModCardViewModel>())
                {
                    bool isEnabled = !card.Model.Mod.IsDisabled;
                    if (card.IsEnabled != isEnabled)
                        card.RefreshState();
                }
            });
    }

    public void OnPageEntered()
    {
        if (_currentProfile is not null)
        {
            RefreshSelectionSnapshot();
            _contentRefreshed.OnNext(Unit.Default);
        }
    }

    public void RefreshSelectionSnapshot()
    {
        CancelPendingScrollReset();

        var visibleCards = Mods.Cast<ModCardViewModel>().ToHashSet();
        foreach (var card in _allMods)
        {
            if (!card.Model.Mod.IsDisabled && !visibleCards.Contains(card))
                card.RefreshState();
        }

        _modsFilterRefreshing.OnNext(Unit.Default);
        Mods.RefreshFilter();
        NotifyModCountProperties();
    }

    private async Task RefreshSelectionAfterLayerChangeAsync(bool disabledAnyMod)
    {
        bool scrollResetRequested = disabledAnyMod || _pendingScrollReset is not null;
        CancelPendingScrollReset();
        if (scrollResetRequested && BeforeRemovingMods is { } beforeRemoving)
        {
            using var pending = new CancellationTokenSource();
            _pendingScrollReset = pending;
            try
            {
                await beforeRemoving(pending.Token);
            }
            catch (OperationCanceledException) when (pending.IsCancellationRequested)
            {
                return;
            }
            finally
            {
                if (ReferenceEquals(_pendingScrollReset, pending))
                    _pendingScrollReset = null;
            }

            if (pending.IsCancellationRequested)
                return;
        }

        RefreshSelectionSnapshot();
    }

    private void CancelPendingScrollReset()
    {
        var pending = _pendingScrollReset;
        _pendingScrollReset = null;
        pending?.Cancel();
    }

    private void RebuildModCards(IReadOnlyCollection<ParsedMod> mods, GameProfile profile)
    {
        CancelPendingScrollReset();
        _allMods = _runtime.ResolveMods(mods, profile)
            .OrderBy(mod => mod.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.TargetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Mod.ModName, StringComparer.OrdinalIgnoreCase)
            .Select(mod => new ModCardViewModel(
                mod,
                _runtime,
                onToggleRequested: ToggleModAsync,
                cardTheme: CurrentCardTheme,
                loadPreviewImages: !mod.Mod.IsDisabled))
            .ToList();

        Mods.Source = _allMods;
        NotifyModCountProperties();
        _contentRefreshed.OnNext(Unit.Default);
    }

    public async Task ApplyPresetAsync(string presetId, PresetMixMode mode)
    {
        bool disabledAnyMod = await _runtime.ApplyPresetToMixAsync(presetId, mode);
        await RefreshSelectionAfterLayerChangeAsync(disabledAnyMod);
    }

    public async Task RemoveMixLayerAsync(Guid layerId)
    {
        bool disabledAnyMod = await _runtime.RemoveMixLayerAsync(layerId);
        await RefreshSelectionAfterLayerChangeAsync(disabledAnyMod);
    }

    public async Task ClearMixAndDisableAllAsync()
    {
        bool disabledAnyMod = await _runtime.ClearMixAndDisableAllAsync();
        await RefreshSelectionAfterLayerChangeAsync(disabledAnyMod);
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
        CancelPendingScrollReset();
        _allMods = [];
        Mods.Source = _allMods;
        CurrentCardTheme = null!;
        NotifyModCountProperties();
        LoadingState = LoadingState.Error;
    }

    private void SyncPresets(List<ModPreset> presets)
    {
        bool hadPresets = HasPresets;
        var existingById = _allPresets.ToDictionary(preset => preset.Id, StringComparer.OrdinalIgnoreCase);
        _allPresets = presets
            .OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
            .Select(preset =>
            {
                if (existingById.TryGetValue(preset.Id, out var existing) &&
                    existing.ModCount == preset.ModNormalizedFolderNames.Count)
                {
                    existing.Name = preset.Name;
                    return existing;
                }

                return new SelectionPresetItemViewModel(preset);
            })
            .ToList();

        ApplyPresetFilter();
        if (hadPresets != HasPresets)
        {
            OnPropertyChanged(nameof(HasPresets));
            OnPropertyChanged(nameof(HasNoPresets));
        }
    }

    private void ApplyPresetFilter()
    {
        string query = PresetSearchText.Trim();
        var matches = _allPresets
            .Where(preset => query.Length == 0 || preset.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var visiblePresets = matches.ToHashSet();

        for (int i = Presets.Count - 1; i >= 0; i--)
        {
            if (!visiblePresets.Contains(Presets[i]))
            {
                Presets.RemoveAt(i);
            }
        }

        for (int i = 0; i < matches.Count; i++)
        {
            var preset = matches[i];
            if (i < Presets.Count && ReferenceEquals(Presets[i], preset))
                continue;

            int currentIndex = Presets.IndexOf(preset);
            if (currentIndex >= 0)
                Presets.Move(currentIndex, i);
            else
                Presets.Insert(i, preset);
        }
    }

    private void SyncMixSnapshot(SelectionMixSnapshot snapshot)
    {
        var layers = snapshot.Layers;
        int prefix = 0;
        while (prefix < MixLayers.Count && prefix < layers.Count && MixLayers[prefix].Matches(layers[prefix]))
        {
            MixLayers[prefix].Update(layers[prefix]);
            prefix++;
        }

        // Keep the rows on either side of a changed span, including their updated removal indices.
        int oldEnd = MixLayers.Count;
        int newEnd = layers.Count;
        while (oldEnd > prefix && newEnd > prefix && MixLayers[oldEnd - 1].Matches(layers[newEnd - 1]))
        {
            oldEnd--;
            newEnd--;
            MixLayers[oldEnd].Update(layers[newEnd]);
        }

        for (int i = oldEnd - 1; i >= prefix; i--)
        {
            MixLayers.RemoveAt(i);
        }

        for (int i = prefix; i < newEnd; i++)
        {
            MixLayers.Insert(i, new SelectionMixLayerItemViewModel(layers[i]));
        }

        TotalEnabledCount = snapshot.TotalEnabledCount;
        HasPresetLayers = snapshot.HasPresetLayers;
        HasNoMixLayers = layers.Count == 0;
    }

    private void RefreshActiveCardTheme()
    {
        if (_currentProfile is null)
            return;

        var resolved = ResolveCardTheme(_currentProfile.Settings.SelectedCardThemeId);
        if (ReferenceEquals(resolved, CurrentCardTheme))
            return;

        CurrentCardTheme = resolved;
        foreach (var modVm in _allMods)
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
