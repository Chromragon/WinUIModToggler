using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class DimensionValueViewModel : ObservableObject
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

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditDimensionValueFields, Unit> EditForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> UpdateName { get; }

    public Action Delete { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public DimensionValueViewModel(
        string key,
        string displayName,
        Action<string> updateName,
        Action delete,
        Func<IEnumerable<string>> getExistingValueNames)
    {
        Key = key;
        DisplayName = displayName;

        UpdateName = updateName;
        Delete = delete;

        var editFields = new EditDimensionValueFields
        {
            ValueName = new FormField<string>(
                displayName,
                Validators.Required("Value name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Value name cannot start or end with spaces."),
                Validators.Unique(
                    () => getExistingValueNames()
                        .Where(name => name != DisplayName),
                    "This value already exists in this dimension."))
        };

        EditForm = FormGroup
            .Create(editFields)
            .OnSubmit(fields =>
            {
                UpdateName(fields.ValueName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class EditDimensionValueFields
{
    public required FormField<string> ValueName { get; init; }
}
