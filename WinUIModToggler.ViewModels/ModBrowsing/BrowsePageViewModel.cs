using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Mods;

public enum BrowseMode
{
    Tracking = 0,
    Focused = 1
}

public sealed partial class BrowsePageViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSectionPickerPrompt))]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial CardTheme CurrentCardTheme { get; private set; } = null!;

    private readonly ObservableCollection<ModCardViewModel> _allMods = [];
    // The repeater receives moves directly. AdvancedCollectionView emits a reset for moves.
    public ObservableCollection<ModCardViewModel> Mods { get; } = [];

    private readonly ObservableCollection<BrowseSectionViewModel> _allSections = [];
    public AdvancedCollectionView Sections { get; }

    [ObservableProperty]
    public partial string SectionSearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial BrowseMode BrowseMode { get; set; } = BrowseMode.Tracking;

    public Selection<StringSelectionOption> NamespaceSelection { get; private set; } = null!;

    public BrowseFiltersViewModel Filters { get; } = new();

    private IReadOnlyList<ResolvedMod> _resolvedMods = [];

    private GameProfile? _gameProfile;

    private readonly Subject<bool> _browseContentRefreshed = new();
    private readonly Subject<bool> _modFiltersApplying = new();
    private readonly Subject<Unit> _modFiltersApplied = new();

    public IObservable<bool> ModFiltersApplying => _modFiltersApplying.AsObservable();
    public IObservable<Unit> ModFiltersApplied => _modFiltersApplied.AsObservable();

    // True when switching content should also return the grid to the top.
    public IObservable<bool> BrowseContentRefreshed =>
        _browseContentRefreshed.AsObservable();

    private IReadOnlyList<ResolvedMod> _currentNamespaceMods = [];

    private string? _currentNamespaceKeyword;

    public string? FocusedSectionKey { get; private set; }

    public bool ShowSectionPickerPrompt =>
        BrowseMode == BrowseMode.Focused &&
        _currentNamespaceKeyword is not null &&
        FocusedSectionKey is null &&
        LoadingState == LoadingState.Success;

    public BrowsePageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Sections = new AdvancedCollectionView(_allSections)
        {
            Filter = FilterSection
        };

        Filters.Changed
            .Subscribe(_ =>
            {
                _modFiltersApplying.OnNext(_allMods.Count(FilterMod) < Mods.Count);
                SyncVisibleModCards();
                Sections.RefreshFilter();
                _modFiltersApplied.OnNext(Unit.Default);
            });

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.SelectedGameProfile,
                (mods, profile) => (
                    Mods: mods,
                    Profile: profile))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x =>
            {
                if (x.Profile is not null)
                {
                    RefreshMods(x.Mods, x.Profile);
                }
                else
                {
                    ClearMods();
                }
            });

        _runtime.SectionIconChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change =>
            {
                if (!string.Equals(_gameProfile?.Settings.ProfileId, change.ProfileId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(_currentNamespaceKeyword, change.NamespaceKeyword, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _allSections.FirstOrDefault(section =>
                    string.Equals(section.Key, change.SectionKey, StringComparison.OrdinalIgnoreCase))
                    ?.UpdateIcon(change.IconPath);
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
            .Subscribe(change => ModCardCollection.ApplyPreviewChange(_allMods, _gameProfile, change));

        _runtime.ModStatesChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(manualChanges =>
            {
                foreach (var modVm in _allMods)
                {
                    modVm.RefreshState(manualChanges.Contains(modVm.Model.Mod));
                }
            });

        NamespaceSelection = new Selection<StringSelectionOption>(ChangeNamespace);
    }

    private void RefreshActiveCardTheme(string? savedThemeId = null)
    {
        if (_gameProfile is null)
            return;

        var resolved = _runtime.GetCardThemeForProfile(_gameProfile);
        if (ReferenceEquals(resolved, CurrentCardTheme))
            return;

        if (savedThemeId is null
            ? string.Equals(resolved.Id, CurrentCardTheme?.Id, StringComparison.OrdinalIgnoreCase)
            : !string.Equals(resolved.Id, savedThemeId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        CurrentCardTheme = resolved;
        foreach (var modVm in _allMods)
        {
            modVm.CardTheme = resolved;
        }
    }

    private void ChangeNamespace(SelectionOption<string>? option) => RefreshNamespace(option, updateCardsInPlace: false);

    private void RefreshNamespace(SelectionOption<string>? option, bool updateCardsInPlace)
    {
        string? namespaceKeyword = option?.Value;
        if (!string.Equals(_currentNamespaceKeyword, namespaceKeyword, StringComparison.OrdinalIgnoreCase))
        {
            FocusedSectionKey = null;
            _currentNamespaceKeyword = namespaceKeyword;
        }

        if (option is null || _gameProfile is null)
        {
            _currentNamespaceMods = [];
            _allSections.Clear();
            Filters.SyncDimensions(null, null, []);
            RefreshVisibleMods();
            return;
        }

        _currentNamespaceMods = _resolvedMods
            .Where(x => string.Equals(
                x.NamespaceRoutingKeyword,
                option.Value,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        var namespaceDefinition = _gameProfile.Namespaces.FirstOrDefault(
            x => string.Equals(
                x.RoutingKeyword,
                option.Value,
                StringComparison.OrdinalIgnoreCase));

        Filters.SyncDimensions(
            _gameProfile.Settings.ProfileId,
            option.Value,
            namespaceDefinition?.Dimensions ?? []);

        RefreshSections(
            option.Value,
            _gameProfile,
            namespaceDefinition,
            _currentNamespaceMods);

        if (updateCardsInPlace && FocusedSectionKey is { } focusedKey &&
            !_currentNamespaceMods.Any(mod => string.Equals(GetSectionKey(mod), focusedKey, StringComparison.OrdinalIgnoreCase)))
        {
            FocusedSectionKey = null;
        }

        RefreshVisibleMods(updateCardsInPlace);
    }

    private void ClearMods()
    {
        _gameProfile = null;
        _resolvedMods = [];
        _currentNamespaceMods = [];
        _allSections.Clear();
        _allMods.Clear();
        SectionSearchText = string.Empty;
        Filters.SyncDimensions(null, null, []);
        if (NamespaceSelection != null)
        {
            NamespaceSelection.SelectedOption = null;
            NamespaceSelection.Options.Clear();
        }
        CurrentCardTheme = null!;
        RefreshVisibleMods();
    }

    private void RefreshMods(
        IReadOnlyCollection<ParsedMod> mods,
        GameProfile profile)
    {
        bool isProfileChanged = !string.Equals(
            _gameProfile?.Settings.ProfileId,
            profile.Settings.ProfileId,
            StringComparison.OrdinalIgnoreCase);

        if (isProfileChanged)
        {
            SectionSearchText = string.Empty;
            FocusedSectionKey = null;
        }

        var previousOption = NamespaceSelection.SelectedOption;

        CurrentCardTheme = _runtime.GetCardThemeForProfile(profile);

        _resolvedMods = _runtime.ResolveMods(mods, profile);
        _gameProfile = profile;

        var namespaceKeywords = _resolvedMods
            .Select(x => x.NamespaceRoutingKeyword)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!isProfileChanged && previousOption is not null &&
            namespaceKeywords.Contains(previousOption.Value, StringComparer.OrdinalIgnoreCase))
        {
            SyncNamespaceOptions(namespaceKeywords);
            RefreshNamespace(previousOption, updateCardsInPlace: true);
            LoadingState = LoadingState.Success;
            return;
        }

        // Rebuild the options without treating the temporary null as a namespace change.
        NamespaceSelection.SetSelectedOption(null);
        NamespaceSelection.Options.Clear();

        foreach (var keyword in namespaceKeywords)
        {
            NamespaceSelection.Options.Add(
                new StringSelectionOption(
                    value: keyword,
                    label: keyword));
        }

        var selectedOption = NamespaceSelection.Options.FirstOrDefault(
            x => string.Equals(
                x.Value,
                previousOption?.Value,
                StringComparison.OrdinalIgnoreCase))
            ?? NamespaceSelection.Options.FirstOrDefault();

        if (selectedOption is null)
        {
            ChangeNamespace(null);
            LoadingState = LoadingState.Error;
            return;
        }

        NamespaceSelection.SelectedOption = selectedOption;

        LoadingState = LoadingState.Success;
    }

    private void SyncNamespaceOptions(IReadOnlyList<string> keywords)
    {
        var options = NamespaceSelection.Options;
        var currentKeywords = keywords.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = options.Count - 1; index >= 0; index--)
        {
            if (!currentKeywords.Contains(options[index].Value))
                options.RemoveAt(index);
        }

        for (int index = 0; index < keywords.Count; index++)
        {
            string keyword = keywords[index];
            if (index >= options.Count || !string.Equals(options[index].Value, keyword, StringComparison.OrdinalIgnoreCase))
                options.Insert(index, new StringSelectionOption(keyword, keyword));
        }
    }

    private void RefreshModCards(IEnumerable<ResolvedMod> namespaceMods, bool updateInPlace)
    {
        if (updateInPlace && _gameProfile is { } profile)
        {
            ModCardCollection.SyncInOrder(_allMods, namespaceMods, CurrentCardTheme, CreateModCard,
                preserveUnchangedPreviews: true, disabledFolderPrefix: profile.Settings.DisabledFolderPrefix);
        }
        else
        {
            _allMods.Clear();
            Mods.Clear();

            foreach (var mod in namespaceMods)
                _allMods.Add(CreateModCard(mod));
        }

        SyncVisibleModCards();
    }

    private void SyncVisibleModCards() =>
        ModCardCollection.SyncOrder(Mods, _allMods.Where(FilterMod).ToArray());

    private ModCardViewModel CreateModCard(ResolvedMod mod) =>
        new(mod, _runtime, onToggleRequested: ToggleModAsync, cardTheme: CurrentCardTheme)
        {
            CardPage = ModCardPage.Browse
        };

    private Task ToggleModAsync(ModCardViewModel targetCard)
    {
        return _runtime.ToggleModWithConflictsAsync(targetCard.Model.Mod);
    }

    private void RefreshSections(
        string selectedNamespace,
        GameProfile profile,
        NamespaceDefinition? namespaceDefinition,
        IReadOnlyCollection<ResolvedMod> resolvedMods)
    {
        _allSections.Clear();

        var namespaceMods = resolvedMods
            .Where(x => string.Equals(
                x.NamespaceRoutingKeyword,
                selectedNamespace,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (namespaceDefinition is not null)
        {
            RefreshManagedSections(profile.Settings.ProfileId, namespaceDefinition, namespaceMods);
            return;
        }

        RefreshInferredSections(selectedNamespace, resolvedMods);
    }

    private void RefreshManagedSections(
    string profileId,
    NamespaceDefinition namespaceDefinition,
    IReadOnlyCollection<ResolvedMod> namespaceMods)
    {
        var populatedSectionKeys = namespaceMods
            .Where(x =>
                x.SectionDefinition is not null &&
                x.TargetDefinition is not null)
            .Select(x => x.SectionDefinition!.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var section in namespaceDefinition.Sections
            .Where(x => populatedSectionKeys.Contains(x.Key))
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            string? iconPath = _runtime.GetSectionIconPath(
                profileId,
                namespaceDefinition.RoutingKeyword,
                section.Key);

            _allSections.Add(new BrowseSectionViewModel(
                key: section.Key,
                displayName: section.DisplayName,
                iconPath: iconPath,
                dimensions: section.Dimensions));
        }
    }

    private void RefreshInferredSections(
        string selectedNamespace,
        IReadOnlyCollection<ResolvedMod> resolvedMods)
    {
        var namespaceMods = resolvedMods
            .Where(x => string.Equals(
                x.NamespaceRoutingKeyword,
                selectedNamespace,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var targetGroup in namespaceMods
            .Where(x => !string.IsNullOrWhiteSpace(x.Mod.Target))
            .GroupBy(
                x => x.Mod.Target,
                StringComparer.OrdinalIgnoreCase)
            .OrderBy(
                x => x.Key,
                StringComparer.OrdinalIgnoreCase))
        {
            _allSections.Add(new BrowseSectionViewModel(
                key: targetGroup.Key,
                displayName: targetGroup.First().TargetDisplayName,
                iconPath: null));
        }

        if (namespaceMods.Any(x => string.IsNullOrWhiteSpace(x.Mod.Target)))
        {
            _allSections.Add(new BrowseSectionViewModel(
                key: string.Empty,
                displayName: "No Target",
                iconPath: null));
        }
    }

    partial void OnSectionSearchTextChanged(string value)
    {
        Sections.RefreshFilter();
    }

    private bool FilterSection(object item)
    {
        var section = (BrowseSectionViewModel)item;

        if (!Filters.MatchesDimensions(section.Dimensions))
            return false;

        var search = SectionSearchText.Trim();

        if (search.Length == 0)
            return true;

        return section.DisplayName.Contains(
            search,
            StringComparison.OrdinalIgnoreCase);
    }

    public ModCardViewModel? GetFirstModForSection(string sectionKey)
    {
        return Mods.FirstOrDefault(x => string.Equals(x.SectionKey, sectionKey, StringComparison.OrdinalIgnoreCase));
    }

    private bool FilterMod(ModCardViewModel mod) =>
        Filters.MatchesDimensions(mod.Model.SectionDefinition?.Dimensions);

    public BrowseSectionViewModel? GetSectionByKey(string sectionKey)
    {
        return _allSections.FirstOrDefault(x => x.Key == sectionKey);
    }

    public BrowseSectionViewModel? GetVisibleSectionByKey(string sectionKey)
    {
        return Sections
            .Cast<BrowseSectionViewModel>()
            .FirstOrDefault(x => string.Equals(x.Key, sectionKey, StringComparison.OrdinalIgnoreCase));
    }

    public void SetFocusedSection(string? sectionKey)
    {
        FocusedSectionKey = sectionKey;

        if (BrowseMode == BrowseMode.Focused)
            RefreshVisibleMods();
    }

    private void RefreshVisibleMods(bool updateCardsInPlace = false)
    {
        // A manual toggle changes the model in place. Keep Browse order independent
        // of activation so the next folder scan does not move that card.
        string disabledPrefix = _gameProfile?.Settings.DisabledFolderPrefix ?? string.Empty;
        var orderedMods = _currentNamespaceMods
            .OrderBy(mod => mod.Mod.Target, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Mod.ModName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => SelectionMixEngine.GetNormalizedFolderName(mod.Mod, disabledPrefix), StringComparer.Ordinal);

        if (BrowseMode == BrowseMode.Tracking)
        {
            // Match the sidebar's section order even when folder names use routing aliases.
            var sectionOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < _allSections.Count; index++)
                sectionOrder.TryAdd(_allSections[index].Key, index);

            RefreshModCards(orderedMods.OrderBy(mod =>
                sectionOrder.GetValueOrDefault(GetSectionKey(mod), int.MaxValue)), updateCardsInPlace);
        }
        else if (FocusedSectionKey is null)
        {
            RefreshModCards([], updateCardsInPlace);
        }
        else
        {
            var focusedMods = orderedMods
                .Where(x => string.Equals(
                    GetSectionKey(x),
                    FocusedSectionKey,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            RefreshModCards(focusedMods, updateCardsInPlace);
        }

        OnPropertyChanged(nameof(ShowSectionPickerPrompt));
        _browseContentRefreshed.OnNext(!updateCardsInPlace);
    }

    private static string GetSectionKey(ResolvedMod mod)
    {
        return mod.SectionDefinition?.Key ?? mod.Mod.Target;
    }

    partial void OnBrowseModeChanged(BrowseMode value)
    {
        if (value == BrowseMode.Focused)
            FocusedSectionKey = null;

        RefreshVisibleMods();
    }
}
