using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class FillSectionViewModel : ObservableObject
{
    private sealed record ThemeBrushOption(CardThemeBrushKey Key, string Label);
    private sealed record BrushTypeOption(CardBrushType Type, string Label);

    private static readonly BrushTypeOption[] BackgroundBrushTypes =
    [
        new(CardBrushType.None, "None"),
        new(CardBrushType.SolidColor, "Solid Color"),
        new(CardBrushType.LinearGradient, "Linear Gradient"),
        new(CardBrushType.ThemeResource, "Theme Resource"),
        new(CardBrushType.Pattern, "Pattern (Stripes)"),
        new(CardBrushType.BackdropBlur, "Backdrop Blur")
    ];

    private static readonly BrushTypeOption[] ForegroundBrushTypes =
        BackgroundBrushTypes.Where(option => option.Type != CardBrushType.Pattern).ToArray();

    private static readonly CardStripeDirection[] StripeDirections =
    [
        CardStripeDirection.Diagonal,
        CardStripeDirection.DiagonalDown,
        CardStripeDirection.Horizontal,
        CardStripeDirection.Vertical
    ];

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
    private readonly BrushTypeOption[] _brushTypeOptions;
    private readonly CardBrushDefinition _brush;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrushType))]
    [NotifyPropertyChangedFor(nameof(ShowStandaloneOpacity))]
    public partial int BrushTypeIndex { get; set; }

    public IReadOnlyList<string> BrushTypeLabels { get; }
    public string BrushTypePlaceholder { get; }
    public CardBrushType BrushType => BrushTypeIndex >= 0 && BrushTypeIndex < _brushTypeOptions.Length
        ? _brushTypeOptions[BrushTypeIndex].Type
        : CardBrushType.DiagonalStripes;
    public bool ShowStandaloneOpacity => BrushType is not (CardBrushType.None or CardBrushType.Pattern or CardBrushType.SolidColor);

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
    public partial double PatternBackgroundOpacityPercent { get; set; } = 100.0;

    [ObservableProperty]
    public partial double PatternStripeOpacityPercent { get; set; } = 100.0;

    [ObservableProperty]
    public partial double PatternStripeSpacing { get; set; } = 7.0;

    [ObservableProperty]
    public partial int StripeDirectionIndex { get; set; }

    [ObservableProperty]
    public partial double BlurAmount { get; set; }

    public double MaxBlurAmount => CardBrushDefinition.MaxBlurAmount;

    [ObservableProperty]
    public partial double OpacityPercent { get; set; } = 100.0;

    public FillSectionViewModel(
        CardBrushDefinition brush,
        Action onChanged,
        string title = "Fill",
        bool allowPatterns = true)
    {
        _brush = brush;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        _brushTypeOptions = allowPatterns ? BackgroundBrushTypes : ForegroundBrushTypes;
        BrushTypeLabels = _brushTypeOptions.Select(option => option.Label).ToArray();
        var type = brush.Type switch
        {
            CardBrushType.ThemeResource when brush.ThemeKey == CardThemeBrushKey.None => CardBrushType.None,
            CardBrushType.DiagonalStripes => CardBrushType.Pattern,
            _ => brush.Type
        };
        BrushTypeIndex = Array.FindIndex(_brushTypeOptions, option => option.Type == type);
        BrushTypePlaceholder = type == CardBrushType.Pattern && !allowPatterns ? "Existing pattern" : "Choose a brush";
        StripeDirectionIndex = brush.Type == CardBrushType.Pattern
            ? Math.Max(0, Array.IndexOf(StripeDirections, brush.PatternStripeDirection))
            : 0;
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
        UpdatePatternOpacityFields();

        if (brush.GradientStops.Count >= 1)
            GradientStartColorHex = brush.GradientStops[0].ColorHex;
        if (brush.GradientStops.Count >= 2)
            GradientEndColorHex = brush.GradientStops[1].ColorHex;

        _suppressUpdates = false;
    }

    partial void OnBrushTypeIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value >= _brushTypeOptions.Length)
            return;

        var newType = _brushTypeOptions[value].Type;
        if (_brush.Type is CardBrushType.DiagonalStripes or CardBrushType.Pattern)
        {
            _brush.PatternBackgroundOpacity ??= _brush.EffectivePatternBackgroundOpacity;
            _brush.PatternStripeOpacity ??= _brush.EffectivePatternStripeOpacity;
        }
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

            case CardBrushType.Pattern:
                UpdatePatternOpacityFields();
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
                if (StripeDirectionIndex >= 0 && StripeDirectionIndex < StripeDirections.Length)
                    _brush.PatternStripeDirection = StripeDirections[StripeDirectionIndex];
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

    private void UpdatePatternOpacityFields()
    {
        bool wasSuppressed = _suppressUpdates;
        _suppressUpdates = true;
        PatternBackgroundOpacityPercent = Math.Round(_brush.EffectivePatternBackgroundOpacity * 100.0, 8);
        PatternStripeOpacityPercent = Math.Round(_brush.EffectivePatternStripeOpacity * 100.0, 8);
        _suppressUpdates = wasSuppressed;
    }

    partial void OnPatternBackgroundOpacityPercentChanged(double value)
    {
        if (_suppressUpdates || BrushType != CardBrushType.Pattern || !double.IsFinite(value))
            return;

        _brush.PatternBackgroundOpacity = Math.Clamp(value, 0.0, 100.0) / 100.0;
        _onChanged();
    }

    partial void OnPatternStripeOpacityPercentChanged(double value)
    {
        if (_suppressUpdates || BrushType != CardBrushType.Pattern || !double.IsFinite(value))
            return;

        _brush.PatternStripeOpacity = Math.Clamp(value, 0.0, 100.0) / 100.0;
        _onChanged();
    }

    partial void OnStripeDirectionIndexChanged(int value)
    {
        if (_suppressUpdates || BrushType != CardBrushType.Pattern || value < 0 || value >= StripeDirections.Length)
            return;

        _brush.Type = CardBrushType.Pattern;
        _brush.PatternStripeDirection = StripeDirections[value];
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
