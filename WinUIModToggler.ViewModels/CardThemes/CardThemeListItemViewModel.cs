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
    public bool IsBuiltIn { get; }
    public bool CanEdit => !IsBuiltIn;
    public string? Description => IsBuiltIn ? "Built-in theme" : null;

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    private readonly Func<IEnumerable<string>> _getExistingThemeNames;

    public FormGroup<EditCardThemeNameFields, Unit> EditDisplayNameForm { get; }

    public FormGroup<EditCardThemeNameFields, Unit> DuplicateThemeForm { get; }

    public Action DeleteTheme { get; }

    public Func<string, Task> ExportThemeAsync { get; }

    public CardThemeListItemViewModel(
        string themeId,
        string displayName,
        string folderPath,
        bool isBuiltIn,
        Action<string, string> renameTheme,
        Action<string, string> duplicateTheme,
        Action<string> deleteTheme,
        Func<string, string, Task> exportTheme,
        Func<IEnumerable<string>> getExistingThemeNames)
    {
        _getExistingThemeNames = getExistingThemeNames;
        ExportThemeAsync = destinationPath => exportTheme(themeId, destinationPath);

        var duplicateNameField = new FormField<string>(
            string.Empty,
            Validators.Required("Theme name cannot be blank."),
            Validators.NoLeadingOrTrailingSpaces("Theme name cannot start or end with spaces."),
            Validators.Unique(getExistingThemeNames, "A card theme with this name already exists."));

        DuplicateThemeForm = FormGroup
            .Create(new EditCardThemeNameFields { DisplayName = duplicateNameField })
            .ResetOnSubmit()
            .OnSubmit(fields =>
            {
                duplicateTheme(themeId, fields.DisplayName.Value);
                return Task.CompletedTask;
            })
            .Build();
        ThemeId = themeId;
        DisplayName = displayName;
        FolderPath = folderPath;
        IsBuiltIn = isBuiltIn;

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

    public string SuggestDuplicateDisplayName() =>
        WinUIModToggler.AppRuntime.Utilities.CardThemePackage.GenerateUniqueCopyName(
            DisplayName,
            _getExistingThemeNames());

    public void SyncFromDomain(string displayName)
    {
        if (!string.Equals(DisplayName, displayName, StringComparison.Ordinal))
        {
            DisplayName = displayName;
            EditDisplayNameForm.Fields.DisplayName.Value = displayName;
        }
    }
}
