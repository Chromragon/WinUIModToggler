using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModTargetEditor : UserControl
{
    private readonly Func<Task> _closeModal;

    public ModTargetEditorViewModel ViewModel { get; }

    public ModTargetEditor(ModTargetEditorViewModel viewModel, Func<Task> closeModal)
    {
        ViewModel = viewModel;
        _closeModal = closeModal;
        InitializeComponent();
        if (!ViewModel.CanSave)
            SaveButton.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];

        ViewModel.PropertyChanged += OnDraftChanged;
    }

    private void OnDraftChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ModTargetEditorViewModel.Change))
            SaveError.IsOpen = false;
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e) => await SaveAsync();

    private async void CancelButton_Click(object sender, RoutedEventArgs e) => await _closeModal();

    private async Task SaveAsync()
    {
        if (!IsEnabled || !ViewModel.CanSave)
            return;

        IsEnabled = false;
        SaveError.IsOpen = false;
        try
        {
            if (await ViewModel.SaveAsync() && IsLoaded)
                await _closeModal();
        }
        catch (Exception ex)
        {
            SaveError.Message = ex.Message;
            SaveError.IsOpen = true;
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void InferredValue_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            UpdateSuggestions(sender);
    }

    private void InferredValue_GotFocus(object sender, RoutedEventArgs args)
    {
        if (sender is AutoSuggestBox box)
            UpdateSuggestions(box);
    }

    private void UpdateSuggestions(AutoSuggestBox box)
    {
        var candidates = box == InferredNamespaceBox
            ? ViewModel.InferredNamespaceNames
            : ViewModel.GetInferredTargetNames(InferredNamespaceBox.Text);
        string text = box.Text.Trim();
        var suggestions = candidates
            .Where(name => name.Contains(text, StringComparison.OrdinalIgnoreCase)
                && !name.Equals(text, StringComparison.OrdinalIgnoreCase))
            .Take(8)
            .ToArray();

        box.ItemsSource = suggestions;
        box.IsSuggestionListOpen = suggestions.Length > 0;
    }
}
