using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Characters;

public sealed partial class CharacterDetailsPageViewModel : ObservableObject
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
    public string CharacterKey { get; private set; } = default!;

    // ==========================================
    // 📦 Domain Context
    // ==========================================
    private GameProfile? _currentGameProfile;
    private CharacterDefinition? _currentCharacter;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty] public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;
    [ObservableProperty] public partial string DisplayName { get; set; } = string.Empty;
    [ObservableProperty] public partial string IconPath { get; set; }

    public Selection<SelectionOption<string>> BaseOutfitSelection { get; private set; } = null!;
    public ObservableCollection<DimensionItemViewModel> Dimensions { get; } = [];
    public ObservableCollection<OutfitItemViewModel> Outfits { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditDisplayNameFields, Unit> EditDisplayNameForm { get; private set; } = null!;
    public FormGroup<AddOutfitFields, Unit> AddOutfitForm { get; private set; } = null!;

    // ==========================================
    // 🔍 UI Data Queries
    // ==========================================
    public IEnumerable<string> GetAvailableKeywords()
    {
        // Global keywords from other characters
        var global = _currentGameProfile!.Characters
            .Where(c => c.Key != CharacterKey)
            .SelectMany(c => c.OutfitVariants)
            .SelectMany(o => o.Keywords);

        // Keywords from outfits currently being edited
        var local = Outfits
            .SelectMany(o => o.Keywords)
            .Select(k => k.Keyword);

        return global.Concat(local).Distinct();
    }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharacterDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(string gameProfileId, string characterKey)
    {
        GameProfileId = gameProfileId;
        CharacterKey = characterKey;

        _runtime.AvailableGameProfiles
            .Select(profiles => profiles.First(p => p.Settings.ProfileId == GameProfileId))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profile => RefreshCharacterDetails(profile))
            .DisposeWith(_disposables);

        BaseOutfitSelection = new Selection<SelectionOption<string>>(UpdateBaseOutfit);
    }

    // ==========================================
    // 🔄 Domain-to-ViewModel Projection
    // ==========================================
    private void RefreshCharacterDetails(GameProfile? profile)
    {
        _currentGameProfile = profile;
        _currentCharacter = profile?.Characters.FirstOrDefault(c => c.Key == CharacterKey)!;

        DisplayName = _currentCharacter.DisplayName;
        //IconSource = _characterIconService.GetCharacterIcon(GameProfileId, CharacterKey)?.Image;
        
        RebuildBaseOutfitSelection();
        RebuildDimensions();
        RebuildOutfits();

        var displayNameFields = new EditDisplayNameFields
        {
            DisplayName = new FormField<string>(
                DisplayName,
                Validators.Required("Display name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                "Display name cannot start or end with spaces."))
        };

        EditDisplayNameForm = FormGroup
            .Create(displayNameFields)
            .OnSubmit(f =>
            {
                UpdateDisplayName(f.DisplayName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var outfitFields = new AddOutfitFields
        {
            OutfitName = new FormField<string>(
                string.Empty,
                Validators.Required("Outfit name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Outfit name cannot start or end with spaces."),
                Validators.Unique(
                    () => Outfits.Select(o => o.DisplayName),
                    "An outfit variant with this name already exists."))
        };

        AddOutfitForm = FormGroup
            .Create(outfitFields)
            .OnSubmit(f =>
            {
                AddOutfitVariant(f.OutfitName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        LoadingState = LoadingState.Success;
    }

    private void RebuildBaseOutfitSelection()
    {
        var character = _currentCharacter!;

        BaseOutfitSelection.Options.Clear();

        foreach (var outfit in character.OutfitVariants)
        {
            BaseOutfitSelection.Options.Add(new SelectionOption<string>(
                value: outfit.Id,
                label: outfit.DisplayName));
        }

        BaseOutfitSelection.SetSelectedOption(
            BaseOutfitSelection.Options.FirstOrDefault(
                option => option.Value == character.SelectedBaseOutfitId));

        if (character.SelectedBaseOutfitId is not null &&
            BaseOutfitSelection.SelectedOption is null)
        {
            // Auto-heal an invalid persisted selection.
            _runtime.SaveCharacterBaseOutfit(GameProfileId, CharacterKey, null);
        }
    }

    private void RebuildDimensions()
    {
        var gameProfile = _currentGameProfile!;
        var character = _currentCharacter!;

        Dimensions.Clear();

        foreach (var dimension in gameProfile.Dimensions)
        {
            var item = new DimensionItemViewModel(
                dimension.Key,
                dimension.DisplayName,
                UpdateCharacterDimensionSelection);

            if (dimension.Values is not null)
            {
                foreach (var value in dimension.Values)
                {
                    item.Selection.Options.Add(
                        new SelectionOption<string>(
                            value: value.Key,
                            label: value.DisplayName));
                }
            }

            character.Dimensions.TryGetValue(dimension.Key, out var selectedValue);

            item.Selection.SetSelectedOption(
                item.Selection.Options.FirstOrDefault(option => option.Value == selectedValue));

            Dimensions.Add(item);
        }
    }

    private void RebuildOutfits()
    {
        var character = _currentCharacter!;
        Outfits.Clear();

        foreach (var outfit in character.OutfitVariants)
        {
            var outfitVm = new OutfitItemViewModel(
                outfit.Id,
                outfit.DisplayName,
                GetAvailableKeywords,
                keyword => AddKeywordToOutfit(outfit.Id, keyword),
                newName => UpdateOutfitDisplayName(outfit.Id, newName),
                () => RemoveCharacterOutfitVariant(outfit.Id),
                () => Outfits.Select(o => o.DisplayName));

            if (outfit.Keywords is not null)
            {
                foreach (var kw in outfit.Keywords)
                {
                    var keywordVm = new OutfitKeywordViewModel(
                        kw,
                        GetAvailableKeywords,
                        (oldKeyword, newKeyword) => UpdateKeywordInOutfit(outfit.Id, oldKeyword, newKeyword),
                        keyword => RemoveKeywordFromOutfit(outfit.Id, keyword));

                    outfitVm.Keywords.Add(keywordVm);
                }
            }

            Outfits.Add(outfitVm);
        }
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void UpdateDisplayName(string newName)
    {
        var cleanedName = newName.Trim();

        _runtime.SaveCharacterDisplayName(GameProfileId, CharacterKey, cleanedName);
        DisplayName = cleanedName;
    }

    private void UpdateBaseOutfit(SelectionOption<string>? selection)
    {
        _runtime.SaveCharacterBaseOutfit(GameProfileId, CharacterKey, selection?.Value);
    }

    public void UpdateCharacterDimensionSelection(string dimensionKey, SelectionOption<string> newSelection)
    {
        var selectedValueId = newSelection.Value;

        // 1. Commit the change directly to the runtime persistence layer
        _runtime.SaveCharacterDimension(GameProfileId, CharacterKey, dimensionKey, selectedValueId);
    }

    public async void UpdateCharacterIconAsync(string sourceFilePath)
    {
        var profile = _currentGameProfile!;

        // 1. Hand off the absolute path to the runtime context to process file tracking and copying
        await Task.Run(() => _runtime.SaveCharacterIcon(GameProfileId, CharacterKey, sourceFilePath));

        //if (GameProfileAssets.GetCharacterIconPath(profile, CharacterKey) is string path)
        //    IconSource = new BitmapImage(new Uri(path));
    }

    public void RemoveCharacterIcon()
    {
        _runtime.DeleteCharacterIcon(GameProfileId, CharacterKey);
        //IconSource = null;
    }

    public void AddOutfitVariant(string newOutfitName)
    {
        var cleanedName = newOutfitName.Trim();

        var newOutfitId = _runtime.CreateCharacterOutfit(GameProfileId, CharacterKey, cleanedName);
        var outfitVm = new OutfitItemViewModel(
            newOutfitId,
            cleanedName,
            GetAvailableKeywords,
            keyword => AddKeywordToOutfit(newOutfitId, keyword),
            newName => UpdateOutfitDisplayName(newOutfitId, newName),
            () => RemoveCharacterOutfitVariant(newOutfitId),
            () => Outfits.Select(o => o.DisplayName));

        Outfits.Add(outfitVm);

        BaseOutfitSelection.Options.Add(
        new SelectionOption<string>(
            value: newOutfitId,
            label: cleanedName));
    }

    public void RemoveCharacterOutfitVariant(string outfitId)
    {
        _runtime.RemoveCharacterOutfit(GameProfileId, CharacterKey, outfitId);

        var outfitVm = Outfits.First(o => o.Id == outfitId);

        Outfits.Remove(outfitVm);

        var option = BaseOutfitSelection.Options.First(o => o.Value == outfitId);
        BaseOutfitSelection.Options.Remove(option);
    }

    public void UpdateOutfitDisplayName(string outfitId, string newName)
    {
        var cleanedName = newName.Trim();

        _runtime.UpdateCharacterOutfitDisplayName(GameProfileId, CharacterKey, outfitId, cleanedName);

        var outfitVm = Outfits.First(o => o.Id == outfitId);
        outfitVm.DisplayName = cleanedName;

        BaseOutfitSelection.Options.First(o => o.Value == outfitId).Label = cleanedName;
    }

    public void AddKeywordToOutfit(string outfitId, string newKeyword)
    {
        var outfitVm = Outfits.First(o => o.Id == outfitId);

        // 1. Append the new item to the persistence tracking structure
        var currentKeywords = outfitVm.Keywords
            .Select(k => k.Keyword);

        var updatedKeywords = currentKeywords
            .Append(newKeyword)
            .ToArray();

        _runtime.SaveOutfitKeywords(GameProfileId, CharacterKey, outfitId, updatedKeywords);

        // 2. Create the new keyword view model
        var keywordVm = new OutfitKeywordViewModel(
            newKeyword,
            GetAvailableKeywords,
            (oldKeyword, newKeyword) => UpdateKeywordInOutfit(outfitId, oldKeyword, newKeyword),
            keyword => RemoveKeywordFromOutfit(outfitId, keyword));

        outfitVm.Keywords.Add(keywordVm);
    }

    public void RemoveKeywordFromOutfit(string outfitId, string targetKeyword)
    {
        var outfitVm = Outfits.First(o => o.Id == outfitId);

        // 1. Calculate matching subset exclusions for persistence
        var updatedKeywords = outfitVm.Keywords
            .Where(k => k.Keyword != targetKeyword)
            .Select(k => k.Keyword)
            .ToArray();

        _runtime.SaveOutfitKeywords(GameProfileId, CharacterKey, outfitId, updatedKeywords);

        // 2. Remove the matching UI item
        var keywordVm = outfitVm.Keywords
            .FirstOrDefault(k => k.Keyword == targetKeyword);

        if (keywordVm is not null)
        {
            outfitVm.Keywords.Remove(keywordVm);
        }
    }

    public void UpdateKeywordInOutfit(string outfitId, string oldKeyword, string newKeyword)
    {
        var outfit = Outfits.First(o => o.Id == outfitId);

        var updatedKeywords = outfit.Keywords
            .Select(k => k.Keyword == oldKeyword ? newKeyword : k.Keyword)
            .ToArray();

        _runtime.SaveOutfitKeywords(GameProfileId, CharacterKey, outfitId, updatedKeywords);
    }
}

public sealed class EditDisplayNameFields
{
    public required FormField<string> DisplayName { get; init; }
}

public sealed class AddOutfitFields
{
    public required FormField<string> OutfitName { get; init; }
}