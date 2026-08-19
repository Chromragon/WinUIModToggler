using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.Dimensions;

public partial class DimensionViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty] private string _key = string.Empty;
    [ObservableProperty] private string _displayName = string.Empty;

    public ObservableCollection<DimensionValueViewModel> Values { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddDimensionValueFields, Unit> AddValueForm { get; private set; } = default!;
    public FormGroup<EditDimensionFields, Unit> EditDisplayNameForm { get; private set; } = default!;

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action<string> AddValue { get; private set; } = default!;
    public Action<string> UpdateDisplayName { get; private set; } = default!;
    public Action Delete { get; private set; } = default!;

    // ==========================================
    // 🏗️ Lifecycle Factory & Initialization
    // ==========================================
    private DimensionViewModel() { }

    public static DimensionViewModel Create(
        string key,
        string displayName,
        DimensionsPageViewModel parentVm)
    {
        var instance = new DimensionViewModel
        {
            Key = key,
            DisplayName = displayName
        };

        Func<DimensionViewModel, IEnumerable<string>> getExistingNames = dm =>
            parentVm.Dimensions
                .Where(d => d != dm)
                .Select(d => d.DisplayName);

        instance.AddValue = name =>
            parentVm.AddValueToDimension(instance, name);

        instance.UpdateDisplayName = name =>
            parentVm.UpdateDimensionName(instance, name);

        instance.Delete = () =>
            parentVm.RemoveDimension(instance);

        instance.InitializeForms(getExistingNames);

        return instance;
    }

    private void InitializeForms(Func<DimensionViewModel, IEnumerable<string>> getExistingNames)
    {
        AddValueForm = FormGroup
            .Create(new AddDimensionValueFields
            {
                ValueName = new FormField<string>(
                    string.Empty,
                    Validators.Required("Name cannot be blank."),
                    Validators.NoLeadingOrTrailingSpaces(
                        "Name cannot start or end with spaces."),
                    Validators.Unique(
                        () => Values.Select(v => v.DisplayName),
                        "Name must be unique."))
            })
            .OnSubmit(fields =>
            {
                AddValue(fields.ValueName.Value);
                return Task.CompletedTask;
            })
            .ResetOnSubmit()
            .Build();

        EditDisplayNameForm = FormGroup
            .Create(new EditDimensionFields
            {
                DisplayName = new FormField<string>(
                    DisplayName,
                    Validators.Required("Dimension name cannot be blank."),
                    Validators.NoLeadingOrTrailingSpaces(
                        "Dimension name cannot start or end with spaces."),
                    Validators.Unique(
                        () => getExistingNames(this),
                        "Dimension name must be unique."))
            })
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