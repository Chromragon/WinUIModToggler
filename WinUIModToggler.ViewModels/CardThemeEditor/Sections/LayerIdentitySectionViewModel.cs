using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class LayerIdentitySectionViewModel : ObservableObject
{
    private readonly CardElementDefinition _model;
    private readonly Action _onChanged;

    public string Title { get; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial double OpacityPercent { get; set; }

    public LayerIdentitySectionViewModel(
        CardElementDefinition model,
        Action onChanged,
        string title = "Layer")
    {
        _model = model;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        DisplayName = model.DisplayName;
        OpacityPercent = Math.Round(model.Opacity * 100.0, 0);
    }

    partial void OnDisplayNameChanged(string value)
    {
        if (_model.DisplayName == value)
            return;

        _model.DisplayName = value;
        _onChanged();
    }

    partial void OnOpacityPercentChanged(double value)
    {
        if (double.IsNaN(value))
            return;

        double clamped = Math.Clamp(value, 0.0, 100.0) / 100.0;
        if (Math.Abs(_model.Opacity - clamped) < 0.001)
            return;

        _model.Opacity = clamped;
        _onChanged();
    }
}
