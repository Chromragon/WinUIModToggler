using System;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Services;

public sealed class AppColorPalette
{
    internal UISettings SystemColors { get; } = new();
    public SolidColorBrush Accent { get; } = new();
    private readonly SolidColorBrush _accentPointerOver = new() { Opacity = 0.9 };
    private readonly SolidColorBrush _accentPressed = new() { Opacity = 0.8 };
    private readonly SolidColorBrush _textOnAccent = new();
    // Match the neutral stroke colors in the WinUI Light and Dark field templates.
    private readonly LinearGradientBrush _lightFocusedFieldBorder = CreateFocusedFieldBorder(Color.FromArgb(0x0F, 0, 0, 0));
    private readonly LinearGradientBrush _darkFocusedFieldBorder = CreateFocusedFieldBorder(Color.FromArgb(0x12, 255, 255, 255));
    public SolidColorBrush FillLayer { get; } = new();
    public SolidColorBrush OverrideLayer { get; } = new();

    internal void AttachAccentResources(ResourceDictionary resources)
    {
        // Leave the HighContrast dictionary to the control templates.
        foreach (var theme in new[] { "Light", "Dark" })
        {
            resources.ThemeDictionaries[theme] = new ResourceDictionary
            {
                ["AccentFillColorDefaultBrush"] = Accent,
                ["AccentFillColorSecondaryBrush"] = _accentPointerOver,
                ["AccentFillColorTertiaryBrush"] = _accentPressed,
                ["TextOnAccentFillColorPrimaryBrush"] = _textOnAccent,
                ["TextOnAccentFillColorSecondaryBrush"] = _textOnAccent,
                ["TextControlBorderBrushFocused"] = theme == "Light" ? _lightFocusedFieldBorder : _darkFocusedFieldBorder,

                // Give the template aliases direct access to the shared brushes.
                ["NavigationViewSelectionIndicatorForeground"] = Accent,
                ["ListViewItemSelectionIndicatorBrush"] = Accent,
                ["ListViewItemSelectionIndicatorPointerOverBrush"] = Accent,
                ["ListViewItemSelectionIndicatorPressedBrush"] = Accent,
                ["SegmentedPillBackground"] = Accent,
                ["SegmentedPillBackgroundPointerOver"] = _accentPointerOver,
                ["SegmentedPillBackgroundPressed"] = _accentPressed,
                ["TokenItemBackgroundSelected"] = Accent,
                ["TokenItemBackgroundPointerOverSelected"] = _accentPointerOver,
                ["TokenItemBackgroundPressedSelected"] = _accentPressed,
                ["TokenItemBorderBrushSelected"] = Accent,
                ["TokenItemBorderBrushPointerOverSelected"] = _accentPointerOver,
                ["TokenItemBorderBrushPressedSelected"] = _accentPressed,
                ["TokenItemForegroundSelected"] = _textOnAccent,
                ["TokenItemForegroundPointerOverSelected"] = _textOnAccent,
                ["TokenItemForegroundPressedSelected"] = _textOnAccent,
                ["AccentButtonBackground"] = Accent,
                ["AccentButtonBackgroundPointerOver"] = _accentPointerOver,
                ["AccentButtonBackgroundPressed"] = _accentPressed,
                ["AccentButtonForeground"] = _textOnAccent,
                ["AccentButtonForegroundPointerOver"] = _textOnAccent,
                ["AccentButtonForegroundPressed"] = _textOnAccent,
                ["SliderThumbBackground"] = Accent,
                ["SliderThumbBackgroundPointerOver"] = _accentPointerOver,
                ["SliderThumbBackgroundPressed"] = _accentPressed,
                ["SliderTrackValueFill"] = Accent,
                ["SliderTrackValueFillPointerOver"] = _accentPointerOver,
                ["SliderTrackValueFillPressed"] = _accentPressed,
                ["CheckBoxCheckBackgroundStrokeChecked"] = Accent,
                ["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = _accentPointerOver,
                ["CheckBoxCheckBackgroundStrokeCheckedPressed"] = _accentPressed,
                ["CheckBoxCheckBackgroundFillChecked"] = Accent,
                ["CheckBoxCheckBackgroundFillCheckedPointerOver"] = _accentPointerOver,
                ["CheckBoxCheckBackgroundFillCheckedPressed"] = _accentPressed,
                ["CheckBoxCheckGlyphForegroundChecked"] = _textOnAccent,
                ["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = _textOnAccent,
                ["CheckBoxCheckGlyphForegroundCheckedPressed"] = _textOnAccent,
                ["CheckBoxCheckBackgroundStrokeIndeterminate"] = Accent,
                ["CheckBoxCheckBackgroundStrokeIndeterminatePointerOver"] = _accentPointerOver,
                ["CheckBoxCheckBackgroundStrokeIndeterminatePressed"] = _accentPressed,
                ["CheckBoxCheckBackgroundFillIndeterminate"] = Accent,
                ["CheckBoxCheckBackgroundFillIndeterminatePointerOver"] = _accentPointerOver,
                ["CheckBoxCheckBackgroundFillIndeterminatePressed"] = _accentPressed,
                ["CheckBoxCheckGlyphForegroundIndeterminate"] = _textOnAccent,
                ["CheckBoxCheckGlyphForegroundIndeterminatePointerOver"] = _textOnAccent,
                ["CheckBoxCheckGlyphForegroundIndeterminatePressed"] = _textOnAccent,
                ["ToggleSwitchFillOn"] = Accent,
                ["ToggleSwitchFillOnPointerOver"] = _accentPointerOver,
                ["ToggleSwitchFillOnPressed"] = _accentPressed,
                ["ToggleSwitchStrokeOn"] = Accent,
                ["ToggleSwitchStrokeOnPointerOver"] = _accentPointerOver,
                ["ToggleSwitchStrokeOnPressed"] = _accentPressed,
                ["ToggleSwitchKnobFillOn"] = _textOnAccent,
                ["ToggleSwitchKnobFillOnPointerOver"] = _textOnAccent,
                ["ToggleSwitchKnobFillOnPressed"] = _textOnAccent
            };
        }
    }

    internal void Apply(AppColorPreset preset, bool light)
    {
        bool highContrast = new AccessibilitySettings().HighContrast;
        Accent.Color = highContrast ? SystemColors.GetColorValue(UIColorType.Foreground)
            : ResolveAccent(preset, light, SystemColors);
        _accentPointerOver.Color = Accent.Color;
        _accentPressed.Color = Accent.Color;
        _textOnAccent.Color = GetTextOnAccent(Accent.Color);
        _lightFocusedFieldBorder.GradientStops[0].Color = Accent.Color;
        _darkFocusedFieldBorder.GradientStops[0].Color = Accent.Color;
        var fill = ResolveLayer(preset.FillLayer, preset.FillLayerAlpha, DefaultFill(light), light);
        var overwrite = ResolveLayer(preset.OverrideLayer, preset.OverrideLayerAlpha, DefaultOverride(light), light);
        FillLayer.Color = highContrast ? WithAlpha(fill, 0) : fill;
        OverrideLayer.Color = highContrast ? WithAlpha(overwrite, 0) : overwrite;
    }

    internal static SolidColorBrush? CreateTint(AppColorPreset preset)
    {
        if (new AccessibilitySettings().HighContrast)
            return null;

        var tint = ResolveTint(preset);
        return tint.A == 0 ? null : new SolidColorBrush(tint);
    }

    internal static Color ResolveTint(AppColorPreset preset) => Parse(preset.Tint) is { } tint
        ? WithAlpha(tint, preset.TintAlpha ?? (byte)Math.Round(Math.Clamp(preset.TintStrength, 0, 100) * 255 / 100.0))
        : Color.FromArgb(0, 0, 0, 0);

    internal static Color ResolveAccent(AppColorPreset preset, bool light, UISettings colors) =>
        (preset.IsSystemAccent ? null : Parse(preset.Accent)) ??
        colors.GetColorValue(light ? UIColorType.AccentDark1 : UIColorType.AccentLight2);

    internal static Color ResolveLayer(string? hex, byte? alpha, Color fallback, bool light) =>
        WithAlpha(Parse(hex) ?? fallback, alpha ?? (light ? (byte)0x1A : (byte)0x22));

    internal static Color DefaultFill(bool light) => FromRgb(light ? 0x008577u : 0x43C6B7u);
    internal static Color DefaultOverride(bool light) => FromRgb(light ? 0xB46400u : 0xFFB752u);

    internal static Color? Parse(string? hex) =>
        hex is { Length: 6 } && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb)
            ? FromRgb(rgb) : null;

    internal static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";

    private static Color FromRgb(uint rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static LinearGradientBrush CreateFocusedFieldBorder(Color stroke)
    {
        // WinUI uses a hard stop to keep the accent along the lower edge.
        return new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 2),
            RelativeTransform = new ScaleTransform { ScaleY = -1, CenterY = 0.5 },
            GradientStops =
            {
                new GradientStop { Offset = 1 },
                new GradientStop { Offset = 1, Color = stroke }
            }
        };
    }

    private static Color GetTextOnAccent(Color color)
    {
        static double Linearize(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        double luminance = 0.2126 * Linearize(color.R) + 0.7152 * Linearize(color.G) + 0.0722 * Linearize(color.B);
        // Where black and white have equal contrast against the accent.
        return luminance >= 0.1791 ? FromRgb(0x000000) : FromRgb(0xFFFFFF);
    }
}
