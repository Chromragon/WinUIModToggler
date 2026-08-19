using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.Characters;

public sealed partial class OutfitItemViewModel : ObservableObject
{
    // ==========================================
    // 🔑 Domain Identity
    // ==========================================
    public string Id { get; }

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial string DisplayName { get; set; }

    public ObservableCollection<OutfitKeywordViewModel> Keywords { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddKeywordFields, Unit> AddKeywordForm { get; }

    public FormGroup<EditOutfitNameFields, Unit> EditOutfitNameForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> AddKeyword { get; }

    public Action<string> UpdateName { get; }

    public Action Delete { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public OutfitItemViewModel(
        string id,
        string displayName,
        Func<IEnumerable<string>> getAvailableKeywords,
        Action<string> addKeyword,
        Action<string> updateName,
        Action delete,
        Func<IEnumerable<string>> getExistingOutfitNames)
    {
        Id = id;
        DisplayName = displayName;

        AddKeyword = addKeyword;
        UpdateName = updateName;
        Delete = delete;

        var addKeywordFields = new AddKeywordFields
        {
            Keyword = new FormField<string>(
                string.Empty,
                Validators.Required("Keyword cannot be empty."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Keyword cannot start or end with spaces."),
                Validators.Unique(
                    getAvailableKeywords,
                    "Keyword is already assigned to an outfit in this profile."),
                Validators.ValidFolderNamePart(
                    "Keyword contains characters that cannot be used in folder names."))
        };

        AddKeywordForm = FormGroup
            .Create(addKeywordFields)
            .OnSubmit(f =>
            {
                AddKeyword(f.Keyword.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        var editNameFields = new EditOutfitNameFields
        {
            OutfitName = new FormField<string>(
                displayName,
                Validators.Required("Outfit name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Outfit name cannot start or end with spaces."),
                Validators.Unique(
                    () => getExistingOutfitNames()
                        .Where(name => name != DisplayName),
                    "An outfit variant with this name already exists."))
        };

        EditOutfitNameForm = FormGroup
            .Create(editNameFields)
            .OnSubmit(f =>
            {
                UpdateName(f.OutfitName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class AddKeywordFields
{
    public required FormField<string> Keyword { get; init; }
}

public sealed class EditOutfitNameFields
{
    public required FormField<string> OutfitName { get; init; }
}