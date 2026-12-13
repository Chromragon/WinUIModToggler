using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class TargetListItemViewModel : ObservableObject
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

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public ObservableCollection<TargetKeywordItemViewModel> Keywords { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddTargetKeywordFields, Unit> AddKeywordForm { get; }

    public FormGroup<EditTargetNameFields, Unit> EditTargetNameForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> AddKeyword { get; }

    public Action<string> UpdateName { get; }

    public Action Delete { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public TargetListItemViewModel(
        string id,
        string displayName,
        Func<IEnumerable<string>> getAvailableKeywords,
        Action<string> addKeyword,
        Action<string> updateName,
        Action delete,
        Func<IEnumerable<string>> getExistingTargetNames)
    {
        Id = id;
        DisplayName = displayName;

        AddKeyword = addKeyword;
        UpdateName = updateName;
        Delete = delete;

        var addKeywordFields = new AddTargetKeywordFields
        {
            Keyword = new FormField<string>(
                string.Empty,
                Validators.Required("Keyword cannot be empty."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Keyword cannot start or end with spaces."),
                Validators.Unique(
                    getAvailableKeywords,
                    "Keyword is already assigned to a target in this profile."),
                Validators.ValidRoutingKeyword(
                    "Keyword contains characters or names that cannot be used in folder names.",
                    "Keyword cannot contain '[', ']', '(', ')', or '-' (reserved for mod folder naming)."))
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

        var editNameFields = new EditTargetNameFields
        {
            TargetName = new FormField<string>(
                displayName,
                Validators.Required("Target name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Target name cannot start or end with spaces."),
                Validators.Unique(
                    () => getExistingTargetNames()
                        .Where(name => name != DisplayName),
                    "A target with this name already exists."))
        };

        EditTargetNameForm = FormGroup
            .Create(editNameFields)
            .OnSubmit(f =>
            {
                UpdateName(f.TargetName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class AddTargetKeywordFields
{
    public required FormField<string> Keyword { get; init; }
}

public sealed class EditTargetNameFields
{
    public required FormField<string> TargetName { get; init; }
}
