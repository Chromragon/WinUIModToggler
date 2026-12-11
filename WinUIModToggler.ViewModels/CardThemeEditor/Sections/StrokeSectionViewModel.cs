using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class StrokeSectionViewModel : ObservableObject
{
    private readonly CardCornerRadius _cornerRadius;
    private readonly CardBrushDefinition _borderBrush;
    private readonly ICardStrokeElement _element;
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
    [NotifyPropertyChangedFor(nameof(IsUniform))]
    public partial bool IndependentSides { get; set; }

    public bool IsUniform => !IndependentSides;

    [ObservableProperty]
    public partial double StrokeLeft { get; set; }

    [ObservableProperty]
    public partial double StrokeTop { get; set; }

    [ObservableProperty]
    public partial double StrokeRight { get; set; }

    [ObservableProperty]
    public partial double StrokeBottom { get; set; }

    [ObservableProperty]
    public partial double BorderOpacityPercent { get; set; } = 100.0;

    [ObservableProperty]
    public partial string BorderColorHex { get; set; } = "#525C75";

    public StrokeSectionViewModel(
        ICardStrokeElement element,
        Action onChanged,
        string title = "Stroke & Corner Radius")
    {
        _element = element;
        _cornerRadius = element.CornerRadius;
        _borderBrush = element.BorderBrush;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        CornerTopLeft = _cornerRadius.TopLeft;
        CornerTopRight = _cornerRadius.TopRight;
        CornerBottomRight = _cornerRadius.BottomRight;
        CornerBottomLeft = _cornerRadius.BottomLeft;
        BorderThickness = element.BorderThickness;
        IndependentSides = element.BorderSides != null;
        StrokeLeft = element.BorderSides?.Left ?? BorderThickness;
        StrokeTop = element.BorderSides?.Top ?? BorderThickness;
        StrokeRight = element.BorderSides?.Right ?? BorderThickness;
        StrokeBottom = element.BorderSides?.Bottom ?? BorderThickness;
        BorderColorHex = string.IsNullOrWhiteSpace(_borderBrush.SolidColorHex) ? "#525C75" : _borderBrush.SolidColorHex;
        BorderOpacityPercent = Math.Round(_borderBrush.Opacity * 100.0, 0);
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

    partial void OnIndependentSidesChanged(bool value)
    {
        if (_suppressUpdates) return;
        if (value)
        {
            _element.BorderSides = new(StrokeLeft, StrokeTop, StrokeRight, StrokeBottom);
        }
        else
        {
            // Keep the individual values until the uniform width is edited.
            _element.BorderSides = null;
            _suppressUpdates = true;
            BorderThickness = _element.BorderThickness = StrokeLeft;
            _suppressUpdates = false;
        }
        _onChanged();
    }

    partial void OnStrokeLeftChanged(double value) => UpdateSides(value);
    partial void OnStrokeTopChanged(double value) => UpdateSides(value);
    partial void OnStrokeRightChanged(double value) => UpdateSides(value);
    partial void OnStrokeBottomChanged(double value) => UpdateSides(value);

    private void UpdateSides(double value)
    {
        if (_suppressUpdates || !IndependentSides || !double.IsFinite(value) || value < 0) return;
        _element.BorderSides = new(StrokeLeft, StrokeTop, StrokeRight, StrokeBottom);
        StrokeWidthChanged(value);
    }

    partial void OnBorderThicknessChanged(double value)
    {
        if (_suppressUpdates || IndependentSides || !double.IsFinite(value) || value < 0) return;
        _element.BorderThickness = value;
        StrokeLeft = StrokeTop = StrokeRight = StrokeBottom = value;
        StrokeWidthChanged(value);
    }

    private void StrokeWidthChanged(double value)
    {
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
