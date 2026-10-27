using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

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
    public partial string BorderColorHex { get; set; } = "#FF525C75";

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
        BorderColorHex = borderBrush.SolidColorHex;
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
        }
        _onChanged();
    }

    partial void OnBorderColorHexChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value)) return;
        _borderBrush.Type = CardBrushType.SolidColor;
        _borderBrush.SolidColorHex = value.Trim();
        _onChanged();
    }
}
