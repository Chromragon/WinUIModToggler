using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.ModManagement;

public sealed partial class ModLinksViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public ObservableCollection<ModLinkViewModel> Links { get; } = [];

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<AddLinkFields, Unit> AddLinkForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Func<string, string, Task> AddLink { get; }

    // ==========================================
    // 🏗️ Construction & Form Initialization
    // ==========================================
    public ModLinksViewModel(
        Func<string, string, Task> addLink,
        Func<IEnumerable<string>> getExistingDisplayNames)
    {
        AddLink = addLink;

        var fields = new AddLinkFields
        {
            DisplayName = new FormField<string>(
                string.Empty,
                Validators.Required("Display name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Display name cannot start or end with spaces."),
                Validators.Unique(
                    getExistingDisplayNames,
                    "A link with this name already exists."),
                Validators.ValidFileName(
                    "Display name contains characters that cannot be used in file names.")),

            Url = new FormField<string>(
                string.Empty,
                Validators.Required("URL cannot be blank."),
                Validators.NoSpaces(
                    "URL cannot contain spaces."))
        };

        AddLinkForm = FormGroup
            .Create(fields)
            .OnSubmit(async f =>
            {
                await AddLink(
                    f.DisplayName.Value,
                    f.Url.Value);
            })
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class AddLinkFields
{
    public required FormField<string> DisplayName { get; init; }
    public required FormField<string> Url { get; init; }
}