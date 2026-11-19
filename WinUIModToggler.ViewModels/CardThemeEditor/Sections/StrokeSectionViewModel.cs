using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class StrokeSectionViewModel : ObservableObject
{
    private readonly CardCornerRadius _cornerRadius;
    private readonly CardBrushDefinition _borderBrush;
    private readonly Action<double> _setBorderThickness;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial double CornerTopLeft { get; set; }

    [ObservableProperty]
    public partial double CornerTopRight { get; set; }

    [ObservableProperty]
    public partial double CornerBottomRight { get; set; }

    [ObservableProperty]
    public partial double CornerBottomLeft { get; set; }

    [ObservableProperty]
    public partial double BorderThickness { get; set; }

    [ObservableProperty]
    public partial double BorderOpacityPercent { get; set; } = 100.0;

    [ObservableProperty]
    public partial string BorderColorHex { get; set; } = "#525C75";

    public StrokeSectionViewModel(
        CardCornerRadius cornerRadius,
        double initialBorderThickness,
        Action<double> setBorderThickness,
        CardBrushDefinition borderBrush,
        Action onChanged,
        string title = "Stroke & Corner Radius")
    {
        _cornerRadius = cornerRadius;
        _setBorderThickness = setBorderThickness;
        _borderBrush = borderBrush;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        CornerTopLeft = cornerRadius.TopLeft;
        CornerTopRight = cornerRadius.TopRight;
        CornerBottomRight = cornerRadius.BottomRight;
        CornerBottomLeft = cornerRadius.BottomLeft;
        BorderThickness = initialBorderThickness;
        BorderColorHex = string.IsNullOrWhiteSpace(borderBrush.SolidColorHex) ? "#525C75" : borderBrush.SolidColorHex;
        BorderOpacityPercent = Math.Round(borderBrush.Opacity * 100.0, 0);
        _suppressUpdates = false;
    }

    partial void OnCornerTopLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _cornerRadius.TopLeft = value;
        _onChanged();
    }

    partial void OnCornerTopRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _cornerRadius.TopRight = value;
        _onChanged();
    }

    partial void OnCornerBottomRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _cornerRadius.BottomRight = value;
        _onChanged();
    }

    partial void OnCornerBottomLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _cornerRadius.BottomLeft = value;
        _onChanged();
    }

    partial void OnBorderThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _setBorderThickness(value);
        if (value > 0 && _borderBrush.Type == CardBrushType.None)
        {
            _borderBrush.Type = CardBrushType.SolidColor;
            if (_borderBrush.Opacity <= 0 || BorderOpacityPercent <= 0)
            {
                BorderOpacityPercent = 100.0;
                _borderBrush.Opacity = 1.0;
            }
        }
        _onChanged();
    }

    partial void OnBorderOpacityPercentChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value)) return;
        _borderBrush.Opacity = Math.Clamp(value, 0.0, 100.0) / 100.0;
        _onChanged();
    }

    partial void OnBorderColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value)) return;
        _borderBrush.Type = CardBrushType.SolidColor;
        _borderBrush.SolidColorHex = value.Trim();
        if (_borderBrush.Opacity <= 0 || BorderOpacityPercent <= 0)
        {
            BorderOpacityPercent = 100.0;
            _borderBrush.Opacity = 1.0;
        }
        _onChanged();
    }
}
