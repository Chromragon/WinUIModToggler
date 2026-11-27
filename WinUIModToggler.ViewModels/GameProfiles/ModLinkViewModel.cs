using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModLinkViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    [NotifyPropertyChangedFor(nameof(Url))]
    public partial ModLinkInfo Info { get; internal set; }

    public string DisplayName => Info.DisplayName;
    public string Url => Info.Url;
    public FormGroup<ModLinkFields, Unit> EditLinkForm { get; }
    public Func<Task> Delete { get; }

    internal ModLinkViewModel(
        ModLinkInfo info,
        Func<ModLinkViewModel, string, string, Task> update,
        Func<ModLinkViewModel, Task> delete,
        Func<ModLinkViewModel, IEnumerable<string>> getOtherNames)
    {
        Info = info;
        Delete = () => delete(this);

        EditLinkForm = FormGroup
            .Create(ModLinkFields.Create(DisplayName, Url, () => getOtherNames(this)))
            .OnSubmit(fields => update(this, fields.DisplayName.Value, fields.Url.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }
}

public sealed class ModLinkFields
{
    public required FormField<string> DisplayName { get; init; }
    public required FormField<string> Url { get; init; }

    internal static ModLinkFields Create(string displayName, string url, Func<IEnumerable<string>> getExistingNames) =>
        new()
        {
            DisplayName = new FormField<string>(
                displayName,
                Validators.Required("Display name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Display name cannot start or end with spaces."),
                Validators.Unique(getExistingNames, "A link with this name already exists."),
                Validators.ValidFileName("Display name contains characters that cannot be used in file names.")),
            Url = new FormField<string>(
                url,
                Validators.Required("URL cannot be blank."),
                Validators.NoSpaces("URL cannot contain spaces."))
        };
}
