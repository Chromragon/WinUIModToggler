using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using System;
using System.Runtime.InteropServices;

namespace WinUIModToggler.UI.Behaviors;

public static partial class CursorFix
{
    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr LoadCursorW(
       IntPtr hInstance,
       nint lpCursorName);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetCursor(
        IntPtr hCursor);

    private const int IDC_ARROW = 32512;

    private static readonly IntPtr ArrowCursor =
        LoadCursorW(
            IntPtr.Zero,
            IDC_ARROW);

    public static readonly DependencyProperty EnabledProperty =
        DependencyProperty.RegisterAttached(
            "Enabled",
            typeof(bool),
            typeof(CursorFix),
            new PropertyMetadata(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject obj)
    {
        return (bool)obj.GetValue(EnabledProperty);
    }

    public static void SetEnabled(DependencyObject obj, bool value)
    {
        obj.SetValue(EnabledProperty, value);
    }

    private static void OnEnabledChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        bool enabled = (bool)e.NewValue;

        switch (d)
        {
            case FlyoutBase flyout:
                AttachFlyout(flyout, enabled);
                break;

            case ComboBox comboBox:
                AttachComboBox(comboBox, enabled);
                break;
        }
    }

    private static void AttachFlyout(
        FlyoutBase flyout,
        bool enabled)
    {
        if (enabled)
        {
            flyout.Opened += OnFlyoutOpened;
        }
        else
        {
            flyout.Opened -= OnFlyoutOpened;
        }
    }

    private static void AttachComboBox(
        ComboBox comboBox,
        bool enabled)
    {
        if (enabled)
        {
            comboBox.DropDownOpened += OnComboBoxDropDownOpened;
            comboBox.PointerEntered += OnComboBoxPointerEntered;
        }
        else
        {
            comboBox.DropDownOpened -= OnComboBoxDropDownOpened;
            comboBox.PointerEntered -= OnComboBoxPointerEntered;
        }
    }

    private static void OnFlyoutOpened(
        object sender,
        object e)
    {
        RefreshCursor();
    }

    private static void OnComboBoxDropDownOpened(
        object sender,
        object e)
    {
        RefreshCursor();
    }

    private static void OnComboBoxPointerEntered(
        object sender,
        PointerRoutedEventArgs e)
    {
        if (sender is ComboBox comboBox &&
            !comboBox.IsDropDownOpen)
        {
           RefreshCursor();
        }
    }

    private static void RefreshCursor()
    {
        if (ArrowCursor != IntPtr.Zero)
        {
            SetCursor(ArrowCursor);
        }
    }
}