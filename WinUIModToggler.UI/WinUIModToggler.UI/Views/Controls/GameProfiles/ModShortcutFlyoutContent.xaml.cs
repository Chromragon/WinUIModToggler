using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System.Collections.Generic;
using System.Linq;
using Windows.System;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModShortcutFlyoutContent : UserControl
{
    private readonly Flyout _flyout;
    private readonly HashSet<VirtualKey> _heldKeys = [];
    private readonly List<VirtualKey> _chord = [];
    private bool _isSaving;

    public ModShortcutEditorViewModel ViewModel { get; }

    public ModShortcutFlyoutContent(ModShortcutEditorViewModel viewModel, Flyout flyout)
    {
        ViewModel = viewModel;
        _flyout = flyout;
        InitializeComponent();
    }

    internal void FocusRecorder() => CaptureButton.Focus(FocusState.Programmatic);

    private void CaptureButton_Click(object sender, RoutedEventArgs e) => FocusRecorder();

    private void CaptureButton_LostFocus(object sender, RoutedEventArgs e)
    {
        _heldKeys.Clear();
        _chord.Clear();
    }

    private void CaptureButton_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Tab or VirtualKey.Escape)
            return;

        e.Handled = true;
        var key = GetBindingKey(e);
        if (_heldKeys.Add(key) && !_chord.Contains(key))
            _chord.Add(key);
    }

    private void CaptureButton_PreviewKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Tab or VirtualKey.Escape)
            return;

        e.Handled = true;
        if (!_heldKeys.Remove(GetBindingKey(e)) || _heldKeys.Count != 0)
            return;

        ViewModel.Form.Fields.Shortcut.Value = string.Join(" ", _chord.Select(FormatKey));
        _chord.Clear();
        SaveButton.Focus(FocusState.Programmatic);
    }

    private static VirtualKey GetBindingKey(KeyRoutedEventArgs e) => e.OriginalKey switch
    {
        VirtualKey.LeftShift or VirtualKey.RightShift => VirtualKey.Shift,
        VirtualKey.LeftControl or VirtualKey.RightControl => VirtualKey.Control,
        VirtualKey.LeftMenu or VirtualKey.RightMenu => VirtualKey.Menu,
        VirtualKey.None => e.Key,
        _ => e.OriginalKey
    };

    private static string FormatKey(VirtualKey key) => key switch
    {
        >= VirtualKey.A and <= VirtualKey.Z or >= VirtualKey.F1 and <= VirtualKey.F24 => key.ToString(),
        >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)key).ToString(),
        VirtualKey.Control => "VK_CONTROL",
        VirtualKey.Shift => "VK_SHIFT",
        VirtualKey.Menu => "VK_MENU",
        // The loader accepts Windows virtual-key codes for keys without a simple display name.
        _ => $"0x{(int)key:X2}"
    };

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (!_isSaving)
            _flyout.Hide();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        _isSaving = true;
        try
        {
            await SettingsFormFlyout.SubmitAsync(ViewModel.Form, _flyout, SaveButton, SaveError);
        }
        finally
        {
            _isSaving = false;
        }
    }
}
