using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using Microsoft.UI.Xaml.Media;
using System.Collections.ObjectModel;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels.ModManagement;

public enum CharacterModSortMode
{
    ModName,
    Character,
    Author
}

public partial class CharacterModsPageViewModel : ObservableObject
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🧭 Navigation Context
    // ==========================================
    public string GameProfileId { get; private set; } = default!;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🖼️ UI Asset Cache
    // ==========================================
    private readonly Dictionary<string, ImageSource?> _characterIconCache = [];

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;

    private readonly ObservableCollection<CharacterModListItemViewModel> _allMods = [];

    public AdvancedCollectionView Mods { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    public Selection<SelectionOption<CharacterModSortMode>> SortMode { get; private set; } = default!;

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharacterModsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Mods = new AdvancedCollectionView(_allMods)
        {
            Filter = FilterMod
        };
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        InitializeSortMode();

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.AvailableGameProfiles,
                (mods, profiles) => (
                    Mods: mods,
                    Profile: profiles.First(p => p.Settings.ProfileId == GameProfileId)))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x => RefreshMods(x.Mods, x.Profile))
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshMods(
        IReadOnlyCollection<Mod> mods,
        GameProfile profile)
    {
        _allMods.Clear();

        var resolvedMods = _runtime.ResolveMods(
            mods,
            profile);

        foreach (var resolved in resolvedMods)
        {
            var mod = resolved.Mod;
            var target = resolved.TargetInfo;

            _allMods.Add(new CharacterModListItemViewModel(
                folderName: mod.FolderName,
                folderPath: mod.FolderPath,
                modName: mod.ModName ?? mod.FolderName,
                characterName: target.Character.DisplayName,
                outfitVariant: target.OutfitVariant.DisplayName,
                author: mod.Author ?? "Unknown",
                iconPath: _runtime.GetCharacterIconPath(GameProfileId, target.Character.Key),
                version: mod.Version));
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // 🔍 Filtering
    // ==========================================
    partial void OnSearchTextChanged(string value)
    {
        Mods.RefreshFilter();
    }

    private bool FilterMod(object item)
    {
        var mod = (CharacterModListItemViewModel)item;

        var search = SearchText.Trim();

        if (search.Length == 0)
        {
            return true;
        }

        return
            mod.ModName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            mod.CharacterName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            mod.Author.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            mod.OutfitVariant.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    // ==========================================
    // ↕️ Sorting
    // ==========================================
    private void InitializeSortMode()
    {
        SortMode = new Selection<SelectionOption<CharacterModSortMode>>(
            _ => ApplySorting());

        SortMode.Options.Add(new(CharacterModSortMode.ModName, "Mod Name"));
        SortMode.Options.Add(new(CharacterModSortMode.Character, "Character"));
        SortMode.Options.Add(new(CharacterModSortMode.Author, "Author"));

        SortMode.SetSelectedOption(SortMode.Options.First());
    }

    private void ApplySorting()
    {
        switch (SortMode.SelectedOption!.Value)
        {
            case CharacterModSortMode.Character:
                SetSort(
                    nameof(CharacterModListItemViewModel.CharacterName),
                    nameof(CharacterModListItemViewModel.OutfitVariant),
                    nameof(CharacterModListItemViewModel.ModName));
                break;

            case CharacterModSortMode.Author:
                SetSort(
                    nameof(CharacterModListItemViewModel.Author),
                    nameof(CharacterModListItemViewModel.ModName));
                break;

            default:
                SetSort(
                    nameof(CharacterModListItemViewModel.ModName));
                break;
        }
    }

    private void SetSort(params string[] properties)
    {
        Mods.SortDescriptions.Clear();

        foreach (var property in properties)
        {
            Mods.SortDescriptions.Add(
                new SortDescription(
                    property,
                    SortDirection.Ascending));
        }
    }
}