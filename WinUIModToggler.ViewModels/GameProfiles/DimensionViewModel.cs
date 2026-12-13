using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class DimensionViewModel : ObservableObject
{
    // ==========================================
    // 🔑 Domain Identity
    // ==========================================
    public string Key { get; }

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public ObservableCollection<DimensionValueViewModel> Values { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddDimensionValueFields, Unit> AddValueForm { get; }

    public FormGroup<EditDimensionFields, Unit> EditDisplayNameForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> AddValue { get; }

    public Action<string> UpdateDisplayName { get; }

    public Action Delete { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public DimensionViewModel(
        string key,
        string displayName,
        Action<string> addValue,
        Action<string> updateDisplayName,
        Action delete,
        Func<IEnumerable<string>> getExistingDimensionNames)
    {
        Key = key;
        DisplayName = displayName;

        AddValue = addValue;
        UpdateDisplayName = updateDisplayName;
        Delete = delete;

        var addValueFields = new AddDimensionValueFields
        {
            ValueName = new FormField<string>(
                string.Empty,
                Validators.Required("Name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Name cannot start or end with spaces."),
                Validators.Unique(
                    () => Values.Select(v => v.DisplayName),
                    "Name must be unique."))
        };

        AddValueForm = FormGroup
            .Create(addValueFields)
            .OnSubmit(fields =>
            {
                AddValue(fields.ValueName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        var editFields = new EditDimensionFields
        {
            DisplayName = new FormField<string>(
                displayName,
                Validators.Required("Dimension name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Dimension name cannot start or end with spaces."),
                Validators.Unique(
                    () => getExistingDimensionNames()
                        .Where(name => name != DisplayName),
                    "Dimension name must be unique."))
        };

        EditDisplayNameForm = FormGroup
            .Create(editFields)
            .OnSubmit(fields =>
            {
                UpdateDisplayName(fields.DisplayName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class AddDimensionValueFields
{
    public required FormField<string> ValueName { get; init; }
}

public sealed class EditDimensionFields
{
    public required FormField<string> DisplayName { get; init; }
}
