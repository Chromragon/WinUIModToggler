using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class PresetMissingModsModalContent : UserControl
{
    private readonly Action _onRemoveMissing;
    private readonly Action _closeModal;

    public PresetMissingModsModalContent(
        IReadOnlyList<string> missingModNames,
        Action onRemoveMissing,
        Action closeModal)
    {
        _onRemoveMissing = onRemoveMissing ?? throw new ArgumentNullException(nameof(onRemoveMissing));
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));

        InitializeComponent();
        MissingList.ItemsSource = missingModNames;
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
        _onRemoveMissing();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
    }
}
