using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class GradientStopViewModel : ObservableObject
{
    private readonly CardBrushDefinition _brush;
    private readonly Action _applyGradientOpacity;
    private readonly Action _onChanged;

    internal CardGradientStop Model { get; }

    [ObservableProperty]
    public partial bool CanRemove { get; set; }

    public GradientStopViewModel(CardGradientStop stop, CardBrushDefinition brush, Action applyGradientOpacity, Action onChanged)
    {
        Model = stop;
        _brush = brush;
        _applyGradientOpacity = applyGradientOpacity;
        _onChanged = onChanged;
    }

    public string ColorHex
    {
        get => Model.ColorHex;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            string previous = Model.ColorHex;
            Model.ColorHex = value;
            if (previous == Model.ColorHex)
                return;

            OnPropertyChanged();
            _onChanged();
        }
    }

    public double OpacityPercent
    {
        get => Math.Round(Math.Clamp(Model.Opacity, 0, 1) * Math.Clamp(_brush.Opacity, 0, 1) * 100.0, 8);
        set
        {
            if (!double.IsFinite(value))
                return;

            double opacity = Math.Clamp(value, 0.0, 100.0) / 100.0;
            if (OpacityPercent == opacity * 100.0)
                return;

            _applyGradientOpacity();
            Model.Opacity = opacity;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public double PositionPercent
    {
        get => Math.Round(Model.Offset * 100.0, 8);
        set
        {
            if (!double.IsFinite(value))
                return;

            double offset = Math.Clamp(value, 0.0, 100.0) / 100.0;
            if (Model.Offset == offset)
                return;

            Model.Offset = offset;
            OnPropertyChanged();
            _onChanged();
        }
    }
}
