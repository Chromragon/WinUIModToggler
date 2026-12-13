using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class ConfirmModalContent : UserControl
{
    public bool Confirmed { get; private set; }

    private readonly Action? _onConfirm;
    private readonly Action _closeModal;

    public ConfirmModalContent(
        string title,
        string message,
        string confirmText,
        Action? onConfirm,
        Action closeModal,
        string? notice = null,
        bool focusCancel = false)
    {
        _onConfirm = onConfirm;
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));

        InitializeComponent();

        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
        ConfirmButton.Content = confirmText;

        if (!string.IsNullOrWhiteSpace(notice))
        {
            NoticeBar.Message = notice;
            NoticeBar.Visibility = Visibility.Visible;
            NoticeBar.IsOpen = true;
        }

        Loaded += (_, _) => (focusCancel ? CancelButton : ConfirmButton).Focus(FocusState.Programmatic);
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (Confirmed)
            return;

        Confirmed = true;
        IsEnabled = false;
        _closeModal();
        _onConfirm?.Invoke();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
    }
}
