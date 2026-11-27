using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModTargetEditor : UserControl
{
    public ModTargetEditorViewModel ViewModel { get; }

    public ModTargetEditor(ModTargetEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public void SetSaveError(string? message)
    {
        SaveError.Message = message ?? string.Empty;
        SaveError.IsOpen = message is not null;
    }

    private void InferredNamespace_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        string text = sender.Text.Trim();
        sender.ItemsSource = ViewModel.InferredNamespaceNames
            .Where(name => name.Contains(text, StringComparison.OrdinalIgnoreCase)
                && !name.Equals(text, StringComparison.OrdinalIgnoreCase))
            .Take(8)
            .ToArray();
    }
}
