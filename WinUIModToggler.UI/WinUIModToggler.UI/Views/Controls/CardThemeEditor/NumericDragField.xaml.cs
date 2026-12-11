using System;
using System.Globalization;
using CommunityToolkit.WinUI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class NumericDragField : UserControl
{
    private const double DragDistancePerStep = 8;

    private uint? _dragPointerId;
    private double _dragStartX;
    private double _dragStartValue;

    [GeneratedDependencyProperty]
    public partial string? Header { get; set; }

    [GeneratedDependencyProperty(DefaultValue = Visibility.Visible)]
    public partial Visibility HeaderVisibility { get; set; }

    [GeneratedDependencyProperty(DefaultValue = double.MinValue)]
    public partial double Minimum { get; set; }

    [GeneratedDependencyProperty(DefaultValue = double.MaxValue)]
    public partial double Maximum { get; set; }

    [GeneratedDependencyProperty(DefaultValue = false)]
    public partial bool WholeNumbersOnly { get; set; }

    [GeneratedDependencyProperty]
    public partial double MixedValueBaseline { get; set; }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(NumericDragField), new PropertyMetadata(0d, OnDisplayValueChanged));

    public static readonly DependencyProperty SuffixProperty = DependencyProperty.Register(
        nameof(Suffix), typeof(string), typeof(NumericDragField), new PropertyMetadata(string.Empty, OnDisplayValueChanged));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public string Suffix
    {
        get => (string)GetValue(SuffixProperty);
        set => SetValue(SuffixProperty, value);
    }

    public NumericDragField()
    {
        InitializeComponent();
        RefreshText();
    }

    private static void OnDisplayValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((NumericDragField)sender).RefreshText();

    private double EditBaseline => double.IsNaN(Value) ? MixedValueBaseline : Value;

    private string FormatValue() => double.IsNaN(Value)
        ? string.Empty
        : Value.ToString(CultureInfo.CurrentCulture) + Suffix;

    private void RefreshText()
    {
        if (ValueTextBox is not null)
        {
            ValueTextBox.PlaceholderText = double.IsNaN(Value) ? "Mixed" : string.Empty;
            ValueTextBox.Text = FormatValue();
        }
    }

    private bool TryReadEditedValue(out double value)
    {
        string text = ValueTextBox.Text.Trim();
        if (Suffix.Length > 0 && text.EndsWith(Suffix, StringComparison.Ordinal))
            text = text[..^Suffix.Length];

        return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) &&
            double.IsFinite(value);
    }

    private void SetEditedValue(double value)
    {
        if (WholeNumbersOnly)
            value = Math.Round(value);

        Value = Math.Clamp(value, Minimum, Maximum);
        RefreshText();
    }

    internal void CommitText()
    {
        if (ValueTextBox.Text == FormatValue())
            return;

        if (TryReadEditedValue(out double value))
            SetEditedValue(value);
        else
            RefreshText();
    }

    private void OnBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args) =>
        args.Cancel = args.NewText.Contains('\r') || args.NewText.Contains('\n');

    private void OnValueGotFocus(object sender, RoutedEventArgs e) => ValueTextBox.SelectAll();

    private void OnValueLostFocus(object sender, RoutedEventArgs e) => CommitText();

    private void OnValueKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                CommitText();
                break;
            case VirtualKey.Escape:
                RefreshText();
                break;
            case VirtualKey.Up:
            case VirtualKey.Down:
                double baseline = TryReadEditedValue(out double value) ? value : EditBaseline;
                SetEditedValue(baseline + (e.Key == VirtualKey.Up ? 1 : -1));
                break;
            default:
                return;
        }

        ValueTextBox.SelectAll();
        e.Handled = true;
    }

    private void OnHandlePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (!IsEnabled || _dragPointerId is not null ||
            (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed) ||
            !DragHandle.CapturePointer(e.Pointer))
        {
            return;
        }

        CommitText();
        _dragPointerId = e.Pointer.PointerId;
        _dragStartX = point.Position.X;
        _dragStartValue = EditBaseline;
        e.Handled = true;
    }

    private void OnHandlePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragPointerId != e.Pointer.PointerId)
            return;

        double distance = e.GetCurrentPoint(this).Position.X - _dragStartX;
        double steps = Math.Round(distance / DragDistancePerStep);
        double nextValue = Math.Clamp(_dragStartValue + steps, Minimum, Maximum);
        if (nextValue != Value && (!double.IsNaN(Value) || nextValue != _dragStartValue))
            SetEditedValue(nextValue);

        e.Handled = true;
    }

    private void OnHandlePointerFinished(object sender, PointerRoutedEventArgs e)
    {
        if (_dragPointerId != e.Pointer.PointerId)
            return;

        _dragPointerId = null;
        DragHandle.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }
}

public sealed partial class NumericDragHandle : Grid
{
    public NumericDragHandle()
    {
        Loaded += (_, _) => ProtectedCursor ??= InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }
}
