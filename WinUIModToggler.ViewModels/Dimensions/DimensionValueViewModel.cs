using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.Dimensions;

public partial class DimensionValueViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty] private string _key = string.Empty;
    [ObservableProperty] private string _displayName = string.Empty;

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditDimensionValueFields, Unit> EditForm { get; private set; } = default!;

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> UpdateName { get; private set; } = default!;
    public Action Delete { get; private set; } = default!;

    // ==========================================
    // 🏗️ Lifecycle Factory & Initialization
    // ==========================================
    public static DimensionValueViewModel Create(
        string key,
        string displayName,
        DimensionViewModel parentDim,
        DimensionsPageViewModel parentVm)
    {
        var instance = new DimensionValueViewModel
        {
            Key = key,
            DisplayName = displayName
        };

        instance.UpdateName = (newName) =>
            parentVm.UpdateDimensionValueName(parentDim, instance, newName);

        instance.Delete = () =>
            parentVm.RemoveDimensionValue(parentDim, instance);

        instance.EditForm = FormGroup
            .Create(new EditDimensionValueFields
            {
                ValueName = new FormField<string>(
                    displayName,
                    Validators.Required("Value name cannot be blank."),
                    Validators.NoLeadingOrTrailingSpaces(
                        "Value name cannot start or end with spaces."),
                    Validators.Unique(
                        () => parentDim.Values
                            .Where(v => v != instance)
                            .Select(v => v.DisplayName),
                        "This value already exists in this dimension."))
            })
            .OnSubmit(fields =>
            {
                instance.UpdateName(fields.ValueName.Value);
                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        return instance;
    }
}

public sealed class EditDimensionValueFields
{
    public required FormField<string> ValueName { get; init; }
}