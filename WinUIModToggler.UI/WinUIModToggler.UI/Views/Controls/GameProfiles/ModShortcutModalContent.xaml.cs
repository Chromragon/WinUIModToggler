using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.System;
using System.Threading.Tasks;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModShortcutModalContent : UserControl
{
    private readonly Func<Task> _closeModal;
    private readonly HashSet<VirtualKey> _heldKeys = [];
    private readonly List<VirtualKey> _chord = [];
    private bool _isRecording;

    public ModShortcutEditorViewModel ViewModel { get; }

    public ModShortcutModalContent(ModShortcutEditorViewModel viewModel, Func<Task> closeModal)
    {
        ViewModel = viewModel;
        _closeModal = closeModal;
        InitializeComponent();
        if (!ViewModel.Form.CanSubmit)
            SaveButton.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];

        AddModifierGroups();
    }

    private void AddModifierGroups()
    {
        var binding = ViewModel.Binding;
        for (int index = 0; index < binding.Modifiers.Count; index++)
        {
            ModifierGroups.Children.Add(new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    CreateModifierRow(binding.Modifiers[index], emphasizeLabel: true),
                    CreateModifierRow(binding.SideModifiers[index * 2]),
                    CreateModifierRow(binding.SideModifiers[index * 2 + 1])
                }
            });
        }
    }

    private static Grid CreateModifierRow(ModShortcutModifierChoice choice, bool emphasizeLabel = false)
    {
        var selector = new Segmented
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                new SegmentedItem { Content = "Any" },
                new SegmentedItem { Content = "Held" },
                new SegmentedItem { Content = "Not held" }
            },
            SelectedIndex = choice.StateIndex
        };
        AutomationProperties.SetName(selector, choice.Label);
        selector.SelectionChanged += (_, _) => choice.StateIndex = selector.SelectedIndex;

        var label = new TextBlock
        {
            Text = choice.Label,
            FontWeight = emphasizeLabel ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn(selector, 1);
        return new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(106) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Children = { label, selector }
        };
    }

    private void CaptureButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRecording)
            return;

        CaptureButton.Focus(FocusState.Programmatic);
        SetRecording(true);
    }

    private void CaptureButton_LostFocus(object sender, RoutedEventArgs e) => SetRecording(false);

    private void CaptureButton_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var key = GetBindingKey(e);
        if (!_isRecording || key == VirtualKey.Tab)
            return;

        e.Handled = true;
        if (key == VirtualKey.Escape)
        {
            SetRecording(false);
            return;
        }

        if (!IsModifier(key) && _heldKeys.Add(key) && !_chord.Contains(key))
            _chord.Add(key);
    }

    private void CaptureButton_PreviewKeyUp(object sender, KeyRoutedEventArgs e)
    {
        var key = GetBindingKey(e);
        if (!_isRecording || key == VirtualKey.Tab)
            return;

        e.Handled = true;
        if (!_heldKeys.Remove(key) || _heldKeys.Count != 0)
            return;

        ViewModel.Binding.RecordKeys(string.Join(" ", _chord.Select(FormatKey)));
        SetRecording(false);
    }

    private void SetRecording(bool recording)
    {
        _isRecording = recording;
        _heldKeys.Clear();
        _chord.Clear();
        RecordPrompt.Visibility = recording ? Visibility.Collapsed : Visibility.Visible;
        RecordingPrompt.Visibility = recording ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(CaptureButton, recording ? RecordingPrompt.Text : RecordPrompt.Text);
    }

    private static VirtualKey GetBindingKey(KeyRoutedEventArgs e) =>
        e.OriginalKey == VirtualKey.None ? e.Key : e.OriginalKey;

    private static bool IsModifier(VirtualKey key) => key is
        VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl or
        VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift or
        VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu or
        VirtualKey.LeftWindows or VirtualKey.RightWindows;

    private static string FormatKey(VirtualKey key) => key switch
    {
        >= VirtualKey.A and <= VirtualKey.Z or >= VirtualKey.F1 and <= VirtualKey.F24 => key.ToString(),
        >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)key).ToString(),
        // The loader accepts Windows virtual-key codes for keys without a simple display name.
        _ => $"0x{(int)key:X2}"
    };

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (IsEnabled)
            await _closeModal();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!IsEnabled || !ViewModel.Form.CanSubmit)
            return;

        IsEnabled = false;
        SaveError.IsOpen = false;
        try
        {
            await ViewModel.Form.SubmitAsync();
            if (IsLoaded)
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
}
