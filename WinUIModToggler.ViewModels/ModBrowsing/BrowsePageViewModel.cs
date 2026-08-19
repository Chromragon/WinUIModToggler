using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Mods;

public sealed partial class BrowsePageViewModel : ObservableObject {
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    private readonly ObservableCollection<ModCardViewModel> _allMods = [];

    public AdvancedCollectionView Mods { get; }

    private readonly ObservableCollection<BrowseSectionViewModel> _allSections = [];

    public AdvancedCollectionView Sections { get; }

    [ObservableProperty]
    public partial string SectionSearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCharacterFocusMode { get; set; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public BrowsePageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Mods = new AdvancedCollectionView(_allMods);

        Sections = new AdvancedCollectionView(_allSections)
        {
            Filter = FilterSection
        };

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.CurrentGameProfile,
                (mods, profile) => (
                    Mods: mods,
                    Profile: profile))
            .Where(x => x.Profile is not null)
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x => RefreshMods(
                x.Mods,
                x.Profile!));
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshMods(
        IReadOnlyCollection<Mod> mods,
        GameProfile profile)
    {
        _allMods.Clear();

        var resolvedMods =
            _runtime.ResolveMods(mods, profile);

        foreach (var mod in resolvedMods)
        {
            _allMods.Add(new ModCardViewModel(
                mod,
                _runtime));
        }

        RefreshSections(profile.Settings.ProfileId, resolvedMods);

        LoadingState = LoadingState.Success;
    }

    private void RefreshSections(string profileId, IReadOnlyCollection<CharacterResolvedMod> resolvedMods)
    {
        _allSections.Clear();

        foreach (var characterGroup in resolvedMods
            .GroupBy(x => x.TargetInfo.Character.Key)
            .OrderBy(x => x.First().TargetInfo.Character.DisplayName))
        {
            CharacterDefinition character = characterGroup.First().TargetInfo.Character;

            _allSections.Add(new BrowseSectionViewModel(
                key: character.Key,
                displayName: character.DisplayName,
                iconPath: _runtime.GetCharacterIconPath(profileId, character.Key)));
        }
    }

    partial void OnSectionSearchTextChanged(string value)
    {
        Sections.RefreshFilter();
    }

    private bool FilterSection(object item)
    {
        var section = (BrowseSectionViewModel)item;

        var search = SectionSearchText.Trim();

        if (search.Length == 0)
            return true;

        return section.DisplayName.Contains(
            search,
            StringComparison.OrdinalIgnoreCase);
    }

    public ModCardViewModel? GetFirstModForCharacter(string characterKey)
    {
        return _allMods.FirstOrDefault(
            x => x.CharacterKey == characterKey);
    }

    public BrowseSectionViewModel? GetSectionForCharacter(string characterKey)
    {
        return _allSections.FirstOrDefault(x => x.Key == characterKey);
    }

    public BrowseSectionViewModel? GetVisibleSectionForCharacter(string characterKey)
    {
        return Sections
            .Cast<BrowseSectionViewModel>()
            .FirstOrDefault(x => x.Key == characterKey);
    }
}