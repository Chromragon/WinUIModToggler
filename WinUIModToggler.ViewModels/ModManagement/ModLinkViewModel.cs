using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.ModManagement;

public sealed partial class ModLinkViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial string ShortcutPath { get; set; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial string Url { get; set; }

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditLinkFields, Unit> EditLinkForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public UpdateModLinkHandler Update { get; }

    public Func<Task> Delete { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public ModLinkViewModel(
        string shortcutPath,
        string displayName,
        string url,
        UpdateModLinkHandler update,
        DeleteModLinkHandler delete,
        Func<IEnumerable<string>> getExistingDisplayNames) 
    {
        ShortcutPath = shortcutPath;

        DisplayName = displayName;
        Url = url;

        Update = update;
        Delete = () => delete(this);

        EditLinkForm = FormGroup
            .Create(new EditLinkFields
            {
                DisplayName = new FormField<string>(
                    displayName,
                    Validators.Required(
                        "Display name cannot be blank."),
                    Validators.NoLeadingOrTrailingSpaces(
                        "Display name cannot start or end with spaces."),
                    Validators.Unique(
                        () => getExistingDisplayNames()
                            .Where(x => !x.Equals(
                                DisplayName,
                                StringComparison.OrdinalIgnoreCase)),
                        "A link with this name already exists."),
                    Validators.ValidFileName(
                        "Display name contains characters that cannot be used in file names.")),

                Url = new FormField<string>(
                    url,
                    Validators.Required(
                        "URL cannot be blank."),
                    Validators.NoSpaces(
                        "URL cannot contain spaces."))
            })
            .OnSubmit(fields =>
                Update(
                    ShortcutPath,
                    fields.DisplayName.Value,
                    fields.Url.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class EditLinkFields
{
    public required FormField<string> DisplayName { get; init; }
    public required FormField<string> Url { get; init; }
}

public delegate Task UpdateModLinkHandler(
    string shortcutPath,
    string displayName,
    string url);

public delegate Task DeleteModLinkHandler(
    ModLinkViewModel linkVm);