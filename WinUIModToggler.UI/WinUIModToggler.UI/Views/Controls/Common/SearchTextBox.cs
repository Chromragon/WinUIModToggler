using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class SearchTextBox : TextBox
{
    private const string ClearButtonPartName = "ClearButton";
    private const string ClearButtonVisibleStateName = "ClearButtonVisible";
    private const string ClearButtonCollapsedStateName = "ClearButtonCollapsed";

    private Button? _clearButton;

    public event EventHandler? ClearedWhileUnfocused;

    public SearchTextBox()
    {
        DefaultStyleKey = typeof(SearchTextBox);

        GotFocus += SearchTextBox_FocusChanged;
        LostFocus += SearchTextBox_FocusChanged;
        TextChanged += SearchTextBox_TextChanged;
    }

    protected override void OnApplyTemplate()
    {
        if (_clearButton is not null)
        {
            _clearButton.Click -= ClearButton_Click;
            _clearButton.PointerEntered -= ClearButton_PointerEntered;
            _clearButton.PointerExited -= ClearButton_PointerExited;
        }

        base.OnApplyTemplate();

        _clearButton = GetTemplateChild(ClearButtonPartName) as Button;

        if (_clearButton is not null)
        {
            _clearButton.Click += ClearButton_Click;
            _clearButton.PointerEntered += ClearButton_PointerEntered;
            _clearButton.PointerExited += ClearButton_PointerExited;
        }

        UpdateDeleteButtonState(useTransitions: false);
    }

    private void SearchTextBox_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        UpdateDeleteButtonState(useTransitions: true);
    }

    private void SearchTextBox_FocusChanged(
        object sender,
        RoutedEventArgs e)
    {
        UpdateDeleteButtonState(useTransitions: true);
    }

    private void ClearButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        bool wasFocused = FocusState != FocusState.Unfocused;

        Text = string.Empty;

        if (!wasFocused)
        {
            ClearedWhileUnfocused?.Invoke(this, EventArgs.Empty);
        }

        UpdateDeleteButtonState(useTransitions: true);
    }

    private void ClearButton_PointerEntered(
        object sender,
        PointerRoutedEventArgs e)
    {
        ProtectedCursor = InputSystemCursor.Create(
            InputSystemCursorShape.Arrow);
    }

    private void ClearButton_PointerExited(
        object sender,
        PointerRoutedEventArgs e)
    {
        ProtectedCursor = InputSystemCursor.Create(
            InputSystemCursorShape.IBeam);
    }

    private void UpdateDeleteButtonState(bool useTransitions)
    {
        string stateName = string.IsNullOrEmpty(Text)
            ? ClearButtonCollapsedStateName
            : ClearButtonVisibleStateName;

        VisualStateManager.GoToState(
            this,
            stateName,
            useTransitions);
    }
}
