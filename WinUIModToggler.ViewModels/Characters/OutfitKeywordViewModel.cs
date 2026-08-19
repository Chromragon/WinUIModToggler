using CommunityToolkit.Mvvm.ComponentModel;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.Characters;

public sealed partial class OutfitKeywordViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial string Keyword { get; private set; }

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<EditKeywordFields, Unit> EditKeywordForm { get; }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action Remove { get; }

    // ==========================================
    // 🏗️ Lifecycle Factory & Initialization
    // ==========================================
    public OutfitKeywordViewModel(
        string keyword,
        Func<IEnumerable<string>> getAvailableKeywords,
        Action<string, string> updateKeyword,
        Action<string> removeKeyword)
    {
        Keyword = keyword;

        var fields = new EditKeywordFields
        {
            Keyword = new FormField<string>(
                keyword,
                Validators.Required("Keyword cannot be empty."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Keyword cannot start or end with spaces."),
                Validators.Unique(
                    () => getAvailableKeywords()
                        .Where(k => k != Keyword),
                    "Keyword is already assigned to an outfit."),
                Validators.ValidFolderNamePart(
                    "Keyword contains characters that cannot be used in folder names."))
        };

        EditKeywordForm = FormGroup
            .Create(fields)
            .OnSubmit(f =>
            {
                var cleanedKeyword = f.Keyword.Value.Trim();

                updateKeyword(Keyword, cleanedKeyword);

                Keyword = cleanedKeyword;
                f.Keyword.Value = cleanedKeyword;

                return Task.CompletedTask;
            })
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        Remove = () => removeKeyword(Keyword);
    }
}

public sealed class EditKeywordFields
{
    public required FormField<string> Keyword { get; init; }
}