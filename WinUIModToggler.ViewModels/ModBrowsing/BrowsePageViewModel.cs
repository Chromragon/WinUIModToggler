using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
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
    private readonly SemaphoreSlim _toggleLock = new(1, 1);

    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    [ObservableProperty]
    public partial CardTheme CurrentCardTheme { get; private set; } = null!;

    private readonly ObservableCollection<ModCardViewModel> _allMods = [];
    public AdvancedCollectionView Mods { get; }

    private readonly ObservableCollection<BrowseSectionViewModel> _allSections = [];
    public AdvancedCollectionView Sections { get; }

    [ObservableProperty]
    public partial string SectionSearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial BrowseMode BrowseMode { get; set; } = BrowseMode.Tracking;

    public Selection<StringSelectionOption> NamespaceSelection { get; private set; } = null!;

    public BrowseFiltersViewModel Filters { get; } = new();

    private IReadOnlyList<ResolvedMod> _resolvedMods = [];

    private GameProfile _gameProfile;

    private readonly Subject<Unit> _browseContentRefreshed = new();

    public IObservable<Unit> BrowseContentRefreshed =>
        _browseContentRefreshed.AsObservable();

    private IReadOnlyList<ResolvedMod> _currentNamespaceMods = [];

    private string? _focusedSectionKey;

    public BrowsePageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Mods = new AdvancedCollectionView(_allMods)
        {
            Filter = FilterMod
        };

        Sections = new AdvancedCollectionView(_allSections)
        {
            Filter = FilterSection
        };

        Filters.Changed
            .Subscribe(_ =>
            {
                Mods.RefreshFilter();
                Sections.RefreshFilter();
                _browseContentRefreshed.OnNext(Unit.Default);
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

        _runtime.CardThemes
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ => RefreshActiveCardTheme());

        NamespaceSelection = new Selection<StringSelectionOption>(ChangeNamespace);
    }

    private void RefreshActiveCardTheme()
    {
        if (_gameProfile is null)
            return;

        var resolved = ResolveCardTheme(_gameProfile.Settings.SelectedCardThemeId);
        if (ReferenceEquals(resolved, CurrentCardTheme))
            return;

        CurrentCardTheme = resolved;
        foreach (var modVm in _allMods)
        {
            modVm.CardTheme = resolved;
        }
    }

    private void ChangeNamespace(SelectionOption<string>? option)
    {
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
            .Where(x =>
                !x.IsNamespaceManaged ||
                x.SectionDefinition is not null)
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

        RefreshVisibleMods();
    }

    private void ClearMods()
    {
        _gameProfile = null!;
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
        }

        var previousSelection = NamespaceSelection.SelectedOption?.Value;

        CurrentCardTheme = ResolveCardTheme(
            profile.Settings.SelectedCardThemeId);

        _resolvedMods = _runtime.ResolveMods(mods, profile);
        _gameProfile = profile;

        var namespaceKeywords = _resolvedMods
            .Select(x => x.NamespaceRoutingKeyword)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Clear the current selection so the new selection triggers
        // the namespace-change callback, even when its keyword is unchanged.
        NamespaceSelection.SelectedOption = null;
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
                previousSelection,
                StringComparison.OrdinalIgnoreCase))
            ?? NamespaceSelection.Options.FirstOrDefault();

        if (selectedOption is null)
        {
            _allMods.Clear();
            _allSections.Clear();
            LoadingState = LoadingState.Error;
            return;
        }

        NamespaceSelection.SelectedOption = selectedOption;

        LoadingState = LoadingState.Success;
    }

    private void RefreshModCards(
    IReadOnlyCollection<ResolvedMod> namespaceMods)
    {
        _allMods.Clear();

        foreach (var mod in namespaceMods)
        {
            _allMods.Add(new ModCardViewModel(
                mod,
                _runtime,
                onToggleRequested: ToggleModAsync,
                cardTheme: CurrentCardTheme)
            {
                IsInBrowsePage = true
            });
        }
    }

    private CardTheme ResolveCardTheme(string? themeId)
    {
        var themes = _runtime.GetCardThemes();
        if (!string.IsNullOrWhiteSpace(themeId) && themes.TryGetValue(themeId, out var theme))
        {
            return theme;
        }

        return _runtime.LoadDefaultCardTheme();
    }

    private async Task ToggleModAsync(ModCardViewModel targetCard)
    {
        await _toggleLock.WaitAsync();
        try
        {
            bool turningOn = targetCard.IsDisabled;

            if (turningOn)
            {
                var targetMod = targetCard.Model.Mod;

                if (!string.IsNullOrWhiteSpace(targetMod.Target))
                {
                    var conflictingMods = _allMods
                        .Where(vm => vm != targetCard
                                     && vm.IsEnabled
                                     && string.Equals(
                                         vm.Model.Mod.Target,
                                         targetMod.Target,
                                         StringComparison.OrdinalIgnoreCase)
                                     && string.Equals(
                                         vm.Model.Mod.NamespaceRoutingKeyword,
                                         targetMod.NamespaceRoutingKeyword,
                                         StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    foreach (var sibling in conflictingMods)
                    {
                        await _runtime.ToggleModAsync(sibling.Model.Mod);
                        sibling.RefreshState();
                    }
                }
            }

            await _runtime.ToggleModAsync(targetCard.Model.Mod);
            targetCard.RefreshState();
        }
        finally
        {
            _toggleLock.Release();
        }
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
        return Mods
            .Cast<ModCardViewModel>()
            .FirstOrDefault(x => x.SectionKey == sectionKey);
    }

    private bool FilterMod(object item)
    {
        if (item is not ModCardViewModel mod)
            return false;

        return Filters.MatchesDimensions(mod.Model.SectionDefinition?.Dimensions);
    }

    public BrowseSectionViewModel? GetSectionByKey(string sectionKey)
    {
        return _allSections.FirstOrDefault(x => x.Key == sectionKey);
    }

    public BrowseSectionViewModel? GetVisibleSectionByKey(string sectionKey)
    {
        return Sections
            .Cast<BrowseSectionViewModel>()
            .FirstOrDefault(x => x.Key == sectionKey);
    }

    public void SetFocusedSection(string? sectionKey)
    {
        _focusedSectionKey = sectionKey;

        if (BrowseMode == BrowseMode.Focused)
            RefreshVisibleMods();
    }

    private void RefreshVisibleMods()
    {
        if (BrowseMode == BrowseMode.Tracking)
        {
            RefreshModCards(_currentNamespaceMods);
        }
        else if (_focusedSectionKey is null)
        {
            RefreshModCards([]);
        }
        else
        {
            var focusedMods = _currentNamespaceMods
                .Where(x => string.Equals(
                    GetSectionKey(x),
                    _focusedSectionKey,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            RefreshModCards(focusedMods);
        }

        _browseContentRefreshed.OnNext(Unit.Default);
    }

    private static string GetSectionKey(ResolvedMod mod)
    {
        return mod.SectionDefinition?.Key ?? mod.Mod.Target;
    }

    partial void OnBrowseModeChanged(BrowseMode value)
    {
        if (value == BrowseMode.Focused)
            _focusedSectionKey = null;

        RefreshVisibleMods();
    }
}