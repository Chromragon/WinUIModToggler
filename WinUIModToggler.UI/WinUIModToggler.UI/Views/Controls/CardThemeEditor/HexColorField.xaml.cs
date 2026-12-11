using System;
using System.Linq;
using CommunityToolkit.WinUI;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using WinUIModToggler.UI.Extensions;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class HexColorField : UserControl
{
    private readonly SolidColorBrush _swatchBrush = new(Colors.White);
    private bool _syncingText;
    private bool _pickerIsOpen;

    [GeneratedDependencyProperty]
    public partial string? Header { get; set; }

    [GeneratedDependencyProperty(DefaultValue = Visibility.Visible)]
    public partial Visibility HeaderVisibility { get; set; }

    public static readonly DependencyProperty HexProperty = DependencyProperty.Register(
        nameof(Hex), typeof(string), typeof(HexColorField), new PropertyMetadata("#FFFFFF", OnHexChanged));

    public string Hex
    {
        get => (string)GetValue(HexProperty);
        set => SetValue(HexProperty, value);
    }

    public HexColorField()
    {
        InitializeComponent();
        Swatch.Background = _swatchBrush;
        UpdateDisplay();
    }

    private static void OnHexChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((HexColorField)sender).UpdateDisplay();

    private void UpdateDisplay()
    {
        _swatchBrush.Color = TryReadColor(Hex, allowLegacyLength: true, out var color) ? color : Colors.White;
        if (_syncingText || HexTextBox is null)
            return;

        _syncingText = true;
        try
        {
            HexTextBox.Text = FormatRgb(_swatchBrush.Color);
        }
        finally
        {
            _syncingText = false;
        }
    }

    private static bool TryReadColor(string? input, bool allowLegacyLength, out Color color)
    {
        string digits = input?.Trim() ?? string.Empty;
        if (digits.StartsWith('#'))
            digits = digits[1..];

        bool validLength = digits.Length == 6 || (allowLegacyLength && digits.Length is 3 or 8);
        if (!validLength || !digits.All(Uri.IsHexDigit))
        {
            color = default;
            return false;
        }

        color = digits.ToColor(Colors.White);
        color.A = 255;
        return true;
    }

    private static string FormatRgb(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";

    private void ApplyColor(Color color)
    {
        if (TryReadColor(Hex, allowLegacyLength: true, out var current) && current == color)
            return;

        Hex = "#" + FormatRgb(color);
    }

    private void OnBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args) =>
        args.Cancel = args.NewText.Contains('\r') || args.NewText.Contains('\n');

    private void OnHexGotFocus(object sender, RoutedEventArgs e) => HexTextBox.SelectAll();

    private void OnHexTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingText || !TryReadColor(HexTextBox.Text, allowLegacyLength: false, out var color))
            return;

        _syncingText = true;
        try
        {
            ApplyColor(color);
        }
        finally
        {
            _syncingText = false;
        }
    }

    internal void CommitHexText()
    {
        if (TryReadColor(HexTextBox.Text, allowLegacyLength: true, out var color))
            ApplyColor(color);

        UpdateDisplay();
    }

    private void OnHexLostFocus(object sender, RoutedEventArgs e) => CommitHexText();

    private void OnHexKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                CommitHexText();
                break;
            case VirtualKey.Escape:
                UpdateDisplay();
                break;
            default:
                return;
        }

        HexTextBox.SelectAll();
        e.Handled = true;
    }

    private void OnPickerOpening(object sender, object e)
    {
        CommitHexText();
        Picker.Color = _swatchBrush.Color;
        _pickerIsOpen = true;
    }

    private void OnPickerClosed(object sender, object e) => _pickerIsOpen = false;

    private void OnPickerColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (_pickerIsOpen)
            ApplyColor(args.NewColor);
    }
}

public sealed partial class SwatchColorPicker : CommunityToolkit.WinUI.Controls.ColorPicker
{
    private Slider? _hueSlider;
    private ColorSpectrum? _spectrum;

    protected override void OnApplyTemplate()
    {
        if (_hueSlider is not null)
            _hueSlider.ValueChanged -= OnHueChanged;

        base.OnApplyTemplate();

        if (GetTemplateChild("ContentContainer") is CommunityToolkit.WinUI.Controls.SwitchPresenter panels)
        {
            // The spectrum tab can already be selected before the Toolkit attaches its handler.
            if (panels.Value is null or "")
                panels.Value = "SpectrumItem";

            // The Toolkit grid retains spacing for its empty preview and tab rows.
            if (panels.Parent is Grid layout)
                layout.RowSpacing = 0;
        }

        _spectrum = GetTemplateChild("ColorSpectrumControl") as ColorSpectrum;
        _hueSlider = GetTemplateChild("ColorSpectrumThirdDimensionSlider") as Slider;
        if (_hueSlider is not null)
            _hueSlider.ValueChanged += OnHueChanged;

        if (_spectrum is { } spectrum)
        {
            spectrum.Loaded -= OnSpectrumLoaded;
            spectrum.Loaded += OnSpectrumLoaded;
            HideColorNameToolTip(spectrum);
        }
    }

    private void OnHueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_spectrum is not { } spectrum)
            return;

        var hsv = spectrum.HsvColor;
        float hue = (float)e.NewValue;
        // The Toolkit refreshes the spectrum through its RGB change callback.
        // Hue alone leaves gray, white, and black RGB values unchanged.
        if ((hsv.Y == 0 || hsv.Z == 0) && hsv.X != hue)
        {
            hsv.X = hue;
            spectrum.HsvColor = hsv;
        }
    }

    private static void OnSpectrumLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ColorSpectrum spectrum)
            HideColorNameToolTip(spectrum);
    }

    private static void HideColorNameToolTip(ColorSpectrum spectrum)
    {
        // WinUI opens this named tooltip directly on focus.
        if (spectrum.FindDescendant("SelectionEllipse") is DependencyObject selection &&
            ToolTipService.GetToolTip(selection) is ToolTip tooltip)
        {
            tooltip.Visibility = Visibility.Collapsed;
            tooltip.Opacity = 0;
        }
    }
}
