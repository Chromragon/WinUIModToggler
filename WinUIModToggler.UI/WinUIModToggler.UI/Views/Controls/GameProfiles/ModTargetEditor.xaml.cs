using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;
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

    private async void TargetTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || !ViewModel.CanSave)
            return;

        e.Handled = true;
        await SaveAsync();
    }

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
