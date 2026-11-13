using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.CardThemes;

public sealed class EditCardThemeNameFields
{
    public required FormField<string> DisplayName { get; init; }
}

public sealed partial class CardThemeListItemViewModel : ObservableObject
{
    public string ThemeId { get; }
    public string FolderPath { get; }
    public bool IsDefault { get; }
    public bool CanDelete => !IsDefault;

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    public FormGroup<EditCardThemeNameFields, Unit> EditDisplayNameForm { get; }

    public Action DeleteTheme { get; }

    public CardThemeListItemViewModel(
        string themeId,
        string displayName,
        string folderPath,
        Action<string, string> renameTheme,
        Action<string> deleteTheme,
        Func<IEnumerable<string>> getExistingThemeNames)
    {
        ThemeId = themeId;
        DisplayName = displayName;
        FolderPath = folderPath;
        IsDefault = string.Equals(themeId, "default", StringComparison.OrdinalIgnoreCase);

        DeleteTheme = () => deleteTheme(ThemeId);

        var editFields = new EditCardThemeNameFields
        {
            DisplayName = new FormField<string>(
                displayName,
                Validators.Required("Theme name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Theme name cannot start or end with spaces."),
                Validators.Unique(
                    () => getExistingThemeNames()
                        .Where(name => !string.Equals(name, DisplayName, StringComparison.OrdinalIgnoreCase)),
                    "A card theme with this name already exists."))
        };

        EditDisplayNameForm = FormGroup
            .Create(editFields)
            .OnSubmit(fields =>
            {
                var trimmed = fields.DisplayName.Value.Trim();
                renameTheme(ThemeId, trimmed);
                DisplayName = trimmed;
                return Task.CompletedTask;
            })
            .Build();
    }

    public void SyncFromDomain(string displayName)
    {
        if (!string.Equals(DisplayName, displayName, StringComparison.Ordinal))
        {
            DisplayName = displayName;
            EditDisplayNameForm.Fields.DisplayName.Value = displayName;
        }
    }
}
