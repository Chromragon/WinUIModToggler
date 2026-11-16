using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class ConfirmModalContent : UserControl
{
    private readonly Action _onConfirm;
    private readonly Action _closeModal;

    public ConfirmModalContent(
        string title,
        string message,
        string confirmText,
        Action onConfirm,
        Action closeModal)
    {
        _onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));

        InitializeComponent();

        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
        ConfirmButton.Content = confirmText;

        Loaded += (_, _) => ConfirmButton.Focus(FocusState.Programmatic);
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
        _onConfirm();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
    }
}
