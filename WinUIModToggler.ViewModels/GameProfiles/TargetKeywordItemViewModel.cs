using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class TargetKeywordItemViewModel : ObservableObject
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial string Keyword { get; internal set; }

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
    public TargetKeywordItemViewModel(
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
                    "Keyword is already assigned to a target."),
                Validators.ValidRoutingKeyword(
                    "Keyword contains characters or names that cannot be used in folder names.",
                    "Keyword cannot contain '[', ']', '(', ')', or '-' (reserved for mod folder naming)."))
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
