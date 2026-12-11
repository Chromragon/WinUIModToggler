using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class StrokeSectionViewModel : ObservableObject
{
    private readonly CardBrushDefinition _borderBrush;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title => "STROKE";
    public FourValueEditorViewModel Width { get; }

    [ObservableProperty]
    public partial double BorderOpacityPercent { get; set; } = 100.0;

    [ObservableProperty]
    public partial string BorderColorHex { get; set; } = "#525C75";

    public StrokeSectionViewModel(ICardStrokeElement element, Action onChanged)
    {
        _borderBrush = element.BorderBrush;
        _onChanged = onChanged;

        var sides = element.BorderSides ?? new CardSpacingThickness(element.BorderThickness);
        Width = new FourValueEditorViewModel("Stroke", "Stroke Width", 0, 30,
            sides.Left, sides.Top, sides.Right, sides.Bottom,
            (left, top, right, bottom) =>
            {
                if (left == top && left == right && left == bottom)
                {
                    element.BorderThickness = left;
                    element.BorderSides = null;
                }
                else
                {
                    element.BorderSides = new(left, top, right, bottom);
                }

                StrokeWidthChanged(Math.Max(Math.Max(left, top), Math.Max(right, bottom)));
            });

        _suppressUpdates = true;
        BorderColorHex = string.IsNullOrWhiteSpace(_borderBrush.SolidColorHex) ? "#525C75" : _borderBrush.SolidColorHex;
        BorderOpacityPercent = Math.Round(_borderBrush.Opacity * 100.0, 0);
        _suppressUpdates = false;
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
