using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using Windows.System;

namespace WinUIModToggler.UI.Views.Windows;

internal enum UnsavedThemeChangesChoice
{
    Cancel,
    Save,
    Discard
}

public sealed partial class UnsavedThemeChangesModalContent : UserControl
{
    private readonly Action _closeModal;
    private bool _hasChosen;

    internal UnsavedThemeChangesChoice Choice { get; private set; }

    internal UnsavedThemeChangesModalContent(string themeName, Action closeModal)
    {
        _closeModal = closeModal;
        InitializeComponent();

        MessageTextBlock.Text = $"Save changes to “{themeName}” before closing?";
        Loaded += (_, _) => SaveButton.Focus(FocusState.Programmatic);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e) => Complete(UnsavedThemeChangesChoice.Save);

    private void DiscardButton_Click(object sender, RoutedEventArgs e) => Complete(UnsavedThemeChangesChoice.Discard);

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Complete(UnsavedThemeChangesChoice.Cancel);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Complete(UnsavedThemeChangesChoice.Cancel);
        }
    }

    private void Complete(UnsavedThemeChangesChoice choice)
    {
        if (_hasChosen)
            return;

        _hasChosen = true;
        Choice = choice;
        _closeModal();
    }
}
