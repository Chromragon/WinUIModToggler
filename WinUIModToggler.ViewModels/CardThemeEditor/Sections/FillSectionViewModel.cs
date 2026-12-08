using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class FillSectionViewModel : ObservableObject
{
    private sealed record ThemeBrushOption(CardThemeBrushKey Key, string Label);

    private static readonly ThemeBrushOption[] StandardThemeBrushes =
    [
        new(CardThemeBrushKey.CardBackgroundDefault, "Card background"),
        new(CardThemeBrushKey.LayerFillDefault, "Layer fill"),
        new(CardThemeBrushKey.CardStrokeDefault, "Card border"),
        new(CardThemeBrushKey.TextPrimary, "Primary text"),
        new(CardThemeBrushKey.TextSecondary, "Secondary text"),
        new(CardThemeBrushKey.AccentFillDefault, "Accent")
    ];

    private readonly ThemeBrushOption[] _themeBrushOptions;
    private readonly CardBrushDefinition _brush;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrushType))]
    [NotifyPropertyChangedFor(nameof(IsSolidColor))]
    [NotifyPropertyChangedFor(nameof(IsLinearGradient))]
    [NotifyPropertyChangedFor(nameof(IsThemeResource))]
    [NotifyPropertyChangedFor(nameof(IsDiagonalStripes))]
    [NotifyPropertyChangedFor(nameof(HasBrush))]
    public partial int BrushTypeIndex { get; set; }

    public CardBrushType BrushType => (CardBrushType)BrushTypeIndex;

    public bool HasBrush => BrushTypeIndex != (int)CardBrushType.None;
    public bool IsSolidColor => BrushTypeIndex == (int)CardBrushType.SolidColor;
    public bool IsLinearGradient => BrushTypeIndex == (int)CardBrushType.LinearGradient;
    public bool IsThemeResource => BrushTypeIndex == (int)CardBrushType.ThemeResource;
    public bool IsDiagonalStripes => BrushTypeIndex == (int)CardBrushType.DiagonalStripes;

    [ObservableProperty]
    public partial string SolidColorHex { get; set; } = "#FFFFFF";

    [ObservableProperty]
    public partial string GradientStartColorHex { get; set; } = "#525C75";

    [ObservableProperty]
    public partial string GradientEndColorHex { get; set; } = "#182337";

    public ObservableCollection<string> ThemeBrushLabels { get; }

    [ObservableProperty]
    public partial int SelectedThemeBrushIndex { get; set; }

    [ObservableProperty]
    public partial string PatternBackgroundColorHex { get; set; } = "#1B1B1B";

    [ObservableProperty]
    public partial string PatternStripeColorHex { get; set; } = "#222222";

    [ObservableProperty]
    public partial double PatternStripeSpacing { get; set; } = 7.0;

    [ObservableProperty]
    public partial double BlurAmount { get; set; }

    public double MaxBlurAmount => CardBrushDefinition.MaxBlurAmount;

    [ObservableProperty]
    public partial double OpacityPercent { get; set; } = 100.0;

    public FillSectionViewModel(
        CardBrushDefinition brush,
        Action onChanged,
        string title = "Fill")
    {
        _brush = brush;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        BrushTypeIndex = brush.Type == CardBrushType.ThemeResource && brush.ThemeKey == CardThemeBrushKey.None
            ? (int)CardBrushType.None
            : (int)brush.Type;
        SolidColorHex = string.IsNullOrWhiteSpace(brush.SolidColorHex) ? "#FFFFFF" : brush.SolidColorHex;
        var legacyThemeBrush = GetLegacyThemeBrush(brush.ThemeKey);
        _themeBrushOptions = legacyThemeBrush is null
            ? StandardThemeBrushes
            : [.. StandardThemeBrushes, legacyThemeBrush];
        ThemeBrushLabels = new(_themeBrushOptions.Select(option => option.Label));
        SelectedThemeBrushIndex = FindThemeBrushIndex(brush.ThemeKey);
        PatternBackgroundColorHex = string.IsNullOrWhiteSpace(brush.PatternBackgroundColorHex) ? "#1B1B1B" : brush.PatternBackgroundColorHex;
        PatternStripeColorHex = string.IsNullOrWhiteSpace(brush.PatternStripeColorHex) ? "#222222" : brush.PatternStripeColorHex;
        PatternStripeSpacing = brush.PatternStripeSpacing > 0 ? brush.PatternStripeSpacing : 7.0;
        BlurAmount = brush.BlurAmount;
        OpacityPercent = Math.Round(brush.Opacity * 100.0, 0);

        if (brush.GradientStops.Count >= 1)
            GradientStartColorHex = brush.GradientStops[0].ColorHex;
        if (brush.GradientStops.Count >= 2)
            GradientEndColorHex = brush.GradientStops[1].ColorHex;

        _suppressUpdates = false;
    }

    partial void OnBrushTypeIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > (int)CardBrushType.BackdropBlur)
            return;

        var newType = (CardBrushType)value;
        _brush.Type = newType;

        // Ensure visible opacity if switching from None
        if (newType != CardBrushType.None && (_brush.Opacity <= 0 || OpacityPercent <= 0))
        {
            OpacityPercent = 100.0;
            _brush.Opacity = 1.0;
        }

        switch (newType)
        {
            case CardBrushType.SolidColor:
                if (string.IsNullOrWhiteSpace(SolidColorHex))
                {
                    SolidColorHex = "#FFFFFF";
                }
                _brush.SolidColorHex = SolidColorHex;
                break;

            case CardBrushType.LinearGradient:
                if (string.IsNullOrWhiteSpace(GradientStartColorHex))
                {
                    GradientStartColorHex = "#525C75";
                }
                if (string.IsNullOrWhiteSpace(GradientEndColorHex))
                {
                    GradientEndColorHex = "#182337";
                }
                EnsureTwoGradientStops();
                _brush.GradientStops[0].ColorHex = GradientStartColorHex;
                _brush.GradientStops[1].ColorHex = GradientEndColorHex;
                break;

            case CardBrushType.ThemeResource:
                SelectedThemeBrushIndex = FindThemeBrushIndex(_brush.ThemeKey);
                _brush.ThemeKey = _themeBrushOptions[SelectedThemeBrushIndex].Key;
                break;

            case CardBrushType.DiagonalStripes:
                if (string.IsNullOrWhiteSpace(PatternBackgroundColorHex))
                {
                    PatternBackgroundColorHex = "#1B1B1B";
                }
                if (string.IsNullOrWhiteSpace(PatternStripeColorHex))
                {
                    PatternStripeColorHex = "#222222";
                }
                if (PatternStripeSpacing <= 0 || double.IsNaN(PatternStripeSpacing))
                {
                    PatternStripeSpacing = 7.0;
                }
                _brush.PatternBackgroundColorHex = PatternBackgroundColorHex;
                _brush.PatternStripeColorHex = PatternStripeColorHex;
                _brush.PatternStripeSpacing = PatternStripeSpacing;
                break;
        }

        _onChanged();
    }

    partial void OnSolidColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        _brush.SolidColorHex = value.Trim();
        _onChanged();
    }

    partial void OnGradientStartColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        EnsureTwoGradientStops();
        _brush.GradientStops[0].ColorHex = value.Trim();
        _onChanged();
    }

    partial void OnGradientEndColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        EnsureTwoGradientStops();
        _brush.GradientStops[1].ColorHex = value.Trim();
        _onChanged();
    }

    partial void OnSelectedThemeBrushIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value >= _themeBrushOptions.Length)
            return;

        var key = _themeBrushOptions[value].Key;
        if (key == _brush.ThemeKey)
            return;

        _brush.ThemeKey = key;
        _onChanged();
    }

    private int FindThemeBrushIndex(CardThemeBrushKey key) =>
        Math.Max(0, Array.FindIndex(_themeBrushOptions, option => option.Key == key));

    private static ThemeBrushOption? GetLegacyThemeBrush(CardThemeBrushKey key) => key switch
    {
        CardThemeBrushKey.CardBackgroundSecondary => new(key, "Card background (secondary)"),
        CardThemeBrushKey.DividerStrokeDefault => new(key, "Divider stroke"),
        CardThemeBrushKey.TextDisabled => new(key, "Disabled text"),
        CardThemeBrushKey.SolidBackgroundBase => new(key, "Solid background base"),
        _ => null
    };

    partial void OnPatternBackgroundColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        _brush.PatternBackgroundColorHex = value.Trim();
        _onChanged();
    }

    partial void OnPatternStripeColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        _brush.PatternStripeColorHex = value.Trim();
        _onChanged();
    }

    partial void OnPatternStripeSpacingChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 2)
            return;

        _brush.PatternStripeSpacing = value;
        _onChanged();
    }

    partial void OnBlurAmountChanged(double value)
    {
        if (_suppressUpdates || !double.IsFinite(value))
            return;

        _brush.BlurAmount = value;
        _onChanged();
    }

    partial void OnOpacityPercentChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value))
            return;

        _brush.Opacity = Math.Clamp(value, 0.0, 100.0) / 100.0;
        _onChanged();
    }

    private void EnsureTwoGradientStops()
    {
        while (_brush.GradientStops.Count < 2)
        {
            _brush.GradientStops.Add(new CardGradientStop(
                _brush.GradientStops.Count == 0 ? GradientStartColorHex : GradientEndColorHex,
                _brush.GradientStops.Count == 0 ? 0.0 : 1.0));
        }
    }
}
