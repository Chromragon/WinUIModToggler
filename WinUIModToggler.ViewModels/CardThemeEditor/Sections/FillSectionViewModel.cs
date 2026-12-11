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

    private static readonly BrushTypeOption[] BorderBrushTypes =
        BackgroundBrushTypes.Where(option => option.Type is CardBrushType.SolidColor or CardBrushType.LinearGradient).ToArray();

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
    public bool ShowStandaloneOpacity => BrushType is not (CardBrushType.None or CardBrushType.Pattern or CardBrushType.SolidColor or CardBrushType.LinearGradient);

    [ObservableProperty]
    public partial string SolidColorHex { get; set; } = "#FFFFFF";

    public ObservableCollection<GradientStopViewModel> GradientStops { get; }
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
        bool allowPatterns = true,
        bool borderOnly = false)
    {
        _brush = brush;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        _brushTypeOptions = borderOnly ? BorderBrushTypes : allowPatterns ? BackgroundBrushTypes : ForegroundBrushTypes;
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

        GradientStops = new(brush.GradientStops.Select(CreateStopViewModel));
        UpdateGradientStopRemoval();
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
        if (_brush.Type == CardBrushType.LinearGradient)
        {
            ApplyGradientOpacity();
            _brush.Opacity = OpacityPercent / 100.0;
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
                _brush.Opacity = 1.0;
                if (GradientStops.Count == 0)
                    AddDefaultGradientStops();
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

    private GradientStopViewModel CreateStopViewModel(CardGradientStop stop) =>
        new(stop, _brush, ApplyGradientOpacity, _onChanged);

    // Fold the legacy brush multiplier into every stop before editing individual opacity.
    // Simply inspecting a layer must leave the saved theme untouched.
    private void ApplyGradientOpacity()
    {
        if (_brush.Opacity == 1.0)
            return;

        foreach (var stop in _brush.GradientStops)
            stop.Opacity = Math.Clamp(stop.Opacity, 0, 1) * Math.Clamp(_brush.Opacity, 0, 1);

        _brush.Opacity = 1.0;
    }

    public void AddGradientStop()
    {
        if (GradientStops.Count == 0)
        {
            AddDefaultGradientStops();
            _onChanged();
            return;
        }

        var orderedStops = GradientStops.OrderBy(stop => stop.Model.Offset).ToArray();
        var source = orderedStops[0].Model;
        int insertIndex = GradientStops.IndexOf(orderedStops[0]);
        double start = 0.0;
        double end = Math.Clamp(source.Offset, 0.0, 1.0);

        // Put the new stop in the widest interval, including the space before and after the stops.
        for (int i = 0; i < orderedStops.Length; i++)
        {
            var next = i + 1 < orderedStops.Length ? orderedStops[i + 1] : null;
            double candidateStart = Math.Clamp(orderedStops[i].Model.Offset, 0.0, 1.0);
            double candidateEnd = next is null ? 1.0 : Math.Clamp(next.Model.Offset, 0.0, 1.0);
            if (candidateEnd - candidateStart <= end - start)
                continue;

            start = candidateStart;
            end = candidateEnd;
            source = orderedStops[i].Model;
            insertIndex = next is null ? GradientStops.Count : GradientStops.IndexOf(next);
        }

        var stop = source.Clone();
        stop.Offset = (start + end) / 2;
        InsertGradientStop(insertIndex, stop);
        UpdateGradientStopRemoval();
        _onChanged();
    }

    public void RemoveGradientStop(GradientStopViewModel stop)
    {
        if (GradientStops.Count <= 2)
            return;

        int index = GradientStops.IndexOf(stop);
        if (index < 0)
            return;

        _brush.GradientStops.RemoveAt(index);
        GradientStops.RemoveAt(index);
        UpdateGradientStopRemoval();
        _onChanged();
    }

    private void AddDefaultGradientStops()
    {
        InsertGradientStop(0, new CardGradientStop("#525C75", 0.0));
        InsertGradientStop(1, new CardGradientStop("#182337", 1.0));
    }

    private void InsertGradientStop(int index, CardGradientStop stop)
    {
        _brush.GradientStops.Insert(index, stop);
        GradientStops.Insert(index, CreateStopViewModel(stop));
    }

    private void UpdateGradientStopRemoval()
    {
        bool canRemove = GradientStops.Count > 2;
        foreach (var stop in GradientStops)
            stop.CanRemove = canRemove;
    }
}
