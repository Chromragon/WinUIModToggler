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
public sealed partial class PresetListItemViewModel : ObservableObject
{
    public string Id { get; }
    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        internal set => SetProperty(ref _name, value);
    }
    internal IReadOnlyList<string> ModNames { get; }
    public int ModCount => ModNames.Count;
    public int MissingCount { get; }
    public bool HasMissingMods => MissingCount > 0;
    public string Subtitle
    {
        get
        {
            string countText = ModCount == 1 ? "1 mod" : $"{ModCount} mods";
            return MissingCount > 0 ? $"{countText} · {MissingCount} missing" : countText;
        }
    }

    public PresetListItemViewModel(ModPreset model, int missingCount)
    {
        Id = model.Id;
        Name = model.Name;
        ModNames = model.ModNormalizedFolderNames.ToArray();
        MissingCount = missingCount;
    }

    internal bool Matches(ModPreset preset, int missingCount) =>
        MissingCount == missingCount &&
        ModNames.SequenceEqual(preset.ModNormalizedFolderNames, StringComparer.Ordinal);
}

public sealed partial class PresetsPageViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    private IReadOnlyCollection<ParsedMod> _currentMods = [];
    private GameProfile? _currentProfile;
    private List<ModPreset> _rawPresets = [];
    private List<PresetListItemViewModel> _allPresets = [];
    private string? _lastLoadedPresetId;
    private HashSet<string> _ambiguousModNames = new(StringComparer.OrdinalIgnoreCase);
    private string? _pendingSelectPresetId;

    public ObservableCollection<PresetListItemViewModel> Presets { get; } = [];
    public ObservableCollection<ModCardViewModel> Mods { get; } = [];
    public ObservableCollection<string> MissingModNames { get; } = [];

    private readonly Subject<Unit> _modsUpdating = new();
    public IObservable<Unit> ModsUpdating => _modsUpdating.AsObservable();

    private readonly Subject<Unit> _presetSwitched = new();
    public IObservable<Unit> PresetSwitched => _presetSwitched.AsObservable();

    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial CardTheme CurrentCardTheme { get; private set; } = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPreset))]
    [NotifyPropertyChangedFor(nameof(HasNoSelectedPreset))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetName))]
    public partial PresetListItemViewModel? SelectedPreset { get; set; }

    [ObservableProperty]
    public partial string PresetSearchText { get; set; } = string.Empty;

    public bool HasSelectedPreset => SelectedPreset is not null;
    public bool HasNoSelectedPreset => SelectedPreset is null;
    public string SelectedPresetName => SelectedPreset?.Name ?? string.Empty;
    public string SelectedPresetSummary => SelectedPreset?.Subtitle ?? string.Empty;
    public int MissingModCount => MissingModNames.Count;
    public bool HasMissingMods => MissingModNames.Count > 0;
    public bool HasMods => Mods.Count > 0;
    public bool ShowEmptyModsMessage => HasSelectedPreset && Mods.Count == 0 && MissingModNames.Count == 0;
    public bool HasPresets => _allPresets.Count > 0;
    public bool HasNoPresets => _allPresets.Count == 0;

    public PresetsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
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
                    _lastLoadedPresetId = null;
                }

                if (x.Profile is not null)
                {
                    CurrentCardTheme = _runtime.GetCardThemeForProfile(x.Profile);
                    SyncPresets(refreshSelectedMods: true);
                    LoadingState = LoadingState.Success;
                }
                else
                {
                    ClearPresetsView();
                }
            });

        _runtime.Presets
            .ObserveOnUI(_uiScheduler)
            .Subscribe(presets =>
            {
                _rawPresets = presets;
                SyncPresets();
            });

        _runtime.CardThemeSelectionChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ => RefreshActiveCardTheme());

        _runtime.CardThemeSaved.Select(change => change.ThemeId)
            .Merge(_runtime.CardThemeAssetChanged.Select(change => change.ThemeId))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(RefreshActiveCardTheme);

        _runtime.ModPreviewsChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change => ModCardCollection.ApplyPreviewChange(Mods, _currentProfile, change));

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

    public string? GetPresetNameError(string name, string? existingPresetId = null) =>
        _runtime.GetPresetNameError(name, existingPresetId);

    public void CreatePreset(string name)
    {
        var created = _runtime.CreatePreset(name);
        _pendingSelectPresetId = created.Id;
        var match = _allPresets.FirstOrDefault(p => string.Equals(p.Id, created.Id, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            _pendingSelectPresetId = null;
            SelectedPreset = match;
        }
    }

    public void RenamePreset(string presetId, string newName)
    {
        _runtime.RenamePreset(presetId, newName);
    }

    public void DeletePreset(string presetId)
    {
        _runtime.DeletePreset(presetId);
    }

    public void RemoveMissingModsFromSelectedPreset()
    {
        if (SelectedPreset is null || MissingModNames.Count == 0)
            return;

        _runtime.RemoveModsFromPreset(SelectedPreset.Id, MissingModNames.ToList());
    }

    partial void OnSelectedPresetChanged(PresetListItemViewModel? value)
    {
        RefreshSelectedPresetMods();
    }

    partial void OnPresetSearchTextChanged(string value)
    {
        ApplyPresetFilter();
    }

    private void SyncPresets(bool refreshSelectedMods = false)
    {
        string? previousSelectedId = _pendingSelectPresetId ?? SelectedPreset?.Id;
        string? previousSelectedName = SelectedPreset?.Name;
        _pendingSelectPresetId = null;
        string disabledPrefix = _currentProfile?.Settings.DisabledFolderPrefix ?? "DISABLED ";
        var existingNorms = _currentMods
            .Select(m => SelectionMixEngine.GetNormalizedFolderName(m, disabledPrefix))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool hadPresets = HasPresets;
        var existingById = _allPresets.ToDictionary(preset => preset.Id, StringComparer.OrdinalIgnoreCase);
        _allPresets = _rawPresets
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(preset =>
            {
                int missing = _currentProfile is null
                    ? 0
                    : preset.ModNormalizedFolderNames.Count(name => !existingNorms.Contains(name));

                if (existingById.TryGetValue(preset.Id, out var existing) && existing.Matches(preset, missing))
                {
                    existing.Name = preset.Name;
                    return existing;
                }

                return new PresetListItemViewModel(preset, missing);
            })
            .ToList();

        ApplyPresetFilter();
        if (hadPresets != HasPresets)
        {
            OnPropertyChanged(nameof(HasPresets));
            OnPropertyChanged(nameof(HasNoPresets));
        }

        var nextSelection =
            (!string.IsNullOrWhiteSpace(previousSelectedId)
                ? _allPresets.FirstOrDefault(p => string.Equals(p.Id, previousSelectedId, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? Presets.FirstOrDefault()
            ?? _allPresets.FirstOrDefault();

        if (!ReferenceEquals(SelectedPreset, nextSelection))
        {
            SelectedPreset = nextSelection;
        }
        else if (refreshSelectedMods)
        {
            RefreshSelectedPresetMods();
        }
        else if (previousSelectedName != SelectedPreset?.Name)
        {
            OnPropertyChanged(nameof(SelectedPresetName));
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

        bool restoreSelection = false;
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
            restoreSelection |= ReferenceEquals(SelectedPreset, preset);
        }

        if (restoreSelection)
        {
            OnPropertyChanged(nameof(SelectedPreset));
        }
    }

    private void RefreshSelectedPresetMods()
    {
        bool switchedPreset = !string.Equals(
            _lastLoadedPresetId,
            SelectedPreset?.Id,
            StringComparison.OrdinalIgnoreCase);

        _lastLoadedPresetId = SelectedPreset?.Id;

        MissingModNames.Clear();

        if (_currentProfile is null || SelectedPreset is null)
        {
            Mods.Clear();
            _ambiguousModNames.Clear();
            NotifySelectedPresetDetailsChanged();
            return;
        }

        string disabledPrefix = _currentProfile.Settings.DisabledFolderPrefix;
        var resolvedMods = _runtime.ResolveMods(_currentMods, _currentProfile);
        var byNormalized = new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);
        var ambiguousModNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resolved in resolvedMods)
        {
            string norm = SelectionMixEngine.GetNormalizedFolderName(resolved.Mod, disabledPrefix);
            if (!byNormalized.TryAdd(norm, resolved))
                ambiguousModNames.Add(norm);
        }

        // Presets show one card per normalized name. Check both full snapshots
        // so a duplicate hidden by preset matching cannot look like a rename.
        var ambiguousAcrossReload = _ambiguousModNames;
        ambiguousAcrossReload.UnionWith(ambiguousModNames);
        _ambiguousModNames = ambiguousModNames;

        var matched = new List<ResolvedMod>();
        foreach (string norm in SelectedPreset.ModNames)
        {
            if (byNormalized.TryGetValue(norm, out var resolved))
                matched.Add(resolved);
            else
                MissingModNames.Add(norm);
        }

        _modsUpdating.OnNext(Unit.Default);
        ModCardCollection.Sync(Mods, matched, CurrentCardTheme, mod => new ModCardViewModel(
            mod,
            _runtime,
            cardTheme: CurrentCardTheme,
            canToggle: false,
            showActivationState: false,
            onRemoveFromPresetRequested: RemoveModFromSelectedPresetAsync)
        {
            CardPage = ModCardPage.Presets
        }, preserveUnchangedPreviews: !switchedPreset,
           disabledFolderPrefix: switchedPreset ? null : disabledPrefix,
           ambiguousFolderNames: ambiguousAcrossReload);

        NotifySelectedPresetDetailsChanged();

        if (switchedPreset)
        {
            _presetSwitched.OnNext(Unit.Default);
        }
    }

    private Task RemoveModFromSelectedPresetAsync(ModCardViewModel card)
    {
        if (SelectedPreset is not null)
        {
            _runtime.RemoveModFromPreset(SelectedPreset.Id, card.NormalizedFolderName);
        }

        return Task.CompletedTask;
    }

    private void ClearPresetsView()
    {
        Mods.Clear();
        MissingModNames.Clear();
        _allPresets.Clear();
        Presets.Clear();
        SelectedPreset = null;
        CurrentCardTheme = null!;
        OnPropertyChanged(nameof(HasPresets));
        OnPropertyChanged(nameof(HasNoPresets));
        NotifySelectedPresetDetailsChanged();
        LoadingState = LoadingState.Error;
    }

    private void RefreshActiveCardTheme(string? savedThemeId = null)
    {
        if (_currentProfile is null)
            return;

        var resolved = _runtime.GetCardThemeForProfile(_currentProfile);
        if (ReferenceEquals(resolved, CurrentCardTheme))
            return;

        if (savedThemeId is null
            ? string.Equals(resolved.Id, CurrentCardTheme?.Id, StringComparison.OrdinalIgnoreCase)
            : !string.Equals(resolved.Id, savedThemeId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        CurrentCardTheme = resolved;
        foreach (var modVm in Mods)
        {
            modVm.CardTheme = resolved;
        }
    }

    private void NotifySelectedPresetDetailsChanged()
    {
        OnPropertyChanged(nameof(HasSelectedPreset));
        OnPropertyChanged(nameof(HasNoSelectedPreset));
        OnPropertyChanged(nameof(SelectedPresetName));
        OnPropertyChanged(nameof(SelectedPresetSummary));
        OnPropertyChanged(nameof(MissingModCount));
        OnPropertyChanged(nameof(HasMissingMods));
        OnPropertyChanged(nameof(HasMods));
        OnPropertyChanged(nameof(ShowEmptyModsMessage));
    }
}
