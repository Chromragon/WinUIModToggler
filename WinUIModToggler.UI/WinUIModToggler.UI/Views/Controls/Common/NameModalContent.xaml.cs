using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using Windows.System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class NameModalContent : UserControl
{
    private readonly Action<string> _onConfirm;
    private readonly Action _closeModal;

    public NameModalContent(
        string title,
        string confirmText,
        string initialValue,
        Action<string> onConfirm,
        Action closeModal,
        string fieldLabel,
        string placeholder = "")
    {
        _onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));

        InitializeComponent();

        TitleTextBlock.Text = title;
        ConfirmButton.Content = confirmText;
        NameTextBox.Header = fieldLabel;
        NameTextBox.PlaceholderText = placeholder;
        NameTextBox.Text = initialValue ?? string.Empty;
        UpdateConfirmEnabled();
        if (!ConfirmButton.IsEnabled)
            ConfirmButton.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];

        Loaded += (_, _) =>
        {
            NameTextBox.Focus(FocusState.Programmatic);
            NameTextBox.SelectAll();
        };
    }

    private void NameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateConfirmEnabled();
    }

    private void NameTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && ConfirmButton.IsEnabled)
        {
            e.Handled = true;
            Submit();
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        Submit();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
    }

    private void UpdateConfirmEnabled()
    {
        ConfirmButton.IsEnabled = !string.IsNullOrWhiteSpace(NameTextBox.Text);
    }

    private void Submit()
    {
        string trimmed = NameTextBox.Text.Trim();
        if (trimmed.Length == 0)
            return;

        _closeModal();
        _onConfirm(trimmed);
    }
}
