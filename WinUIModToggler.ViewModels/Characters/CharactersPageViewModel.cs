using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;


namespace WinUIModToggler.ViewModels.Characters;

public partial class CharactersPageViewModel : ObservableObject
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
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;

    private readonly ObservableCollection<CharacterListItemViewModel> _allCharacters = [];

    public AdvancedCollectionView Characters { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddCharacterFields, CharacterListItemViewModel> AddCharacterForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharactersPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Characters = new AdvancedCollectionView(_allCharacters)
        {
            Filter = FilterCharacter
        };

        Characters.SortDescriptions.Add(
            new SortDescription(
                nameof(CharacterListItemViewModel.DisplayName),
                SortDirection.Ascending));

        var fields = new AddCharacterFields
        {
            CharacterName = new FormField<string>(
                string.Empty,
                Validators.Required("Character name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Character name cannot start or end with spaces."),
                Validators.Unique(
                    () => _allCharacters.Select(c => c.DisplayName),
                    "A character with this name already exists."))
        };

        AddCharacterForm = FormGroup
            .Create(fields)
            .OnSubmit(f =>
                Task.FromResult(AddCharacter(f.CharacterName.Value)))
            .ResetOnSubmit()
            .Build();
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        _runtime.AvailableGameProfiles
            .Select(profiles => profiles.First(p => p.Settings.ProfileId == GameProfileId))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(RefreshCharacters)
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshCharacters(GameProfile profile)
    {
        _allCharacters.Clear();

        foreach (var character in profile.Characters)
        {
            _allCharacters.Add(new CharacterListItemViewModel(
                character.Key,
                character.DisplayName,
                "iconPath", // TODO
                DeleteCharacter));
        }

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // 🔍 Filtering
    // ==========================================
    partial void OnSearchTextChanged(string value)
    {
        Characters.RefreshFilter();
    }

    private bool FilterCharacter(object item)
    {
        var character = (CharacterListItemViewModel)item;

        var search = SearchText.Trim();

        return search.Length == 0 ||
               character.DisplayName.Contains(
                   search,
                   StringComparison.OrdinalIgnoreCase);
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public CharacterListItemViewModel AddCharacter(string displayName)
    {
        var cleanedName = displayName.Trim();

        var characterKey = _runtime.CreateCharacter(
            GameProfileId,
            cleanedName);

        var item = new CharacterListItemViewModel(
            characterKey,
            cleanedName,
            "iconPath", // TODO
            DeleteCharacter);

        _allCharacters.Add(item);

        return item;
    }

    public void DeleteCharacter(string characterKey)
    {
        _runtime.DeleteCharacter(GameProfileId, characterKey);

        var character = _allCharacters.First(c => c.CharacterKey == characterKey);

        _allCharacters.Remove(character);
    }
}

public sealed class AddCharacterFields
{
    public required FormField<string> CharacterName { get; init; }
}