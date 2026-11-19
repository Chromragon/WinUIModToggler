using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class SystemElementSectionViewModel : ObservableObject
{
    private readonly CardSystemElement _systemElement;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial double StrokeThickness { get; set; }

    [ObservableProperty]
    public partial double CornerRadius { get; set; } = 10.0;

    public SystemElementSectionViewModel(
        CardSystemElement systemElement,
        Action onChanged,
        string title = "Active Border")
    {
        _systemElement = systemElement;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        StrokeThickness = systemElement.StrokeThickness;
        CornerRadius = systemElement.CornerRadius;
        _suppressUpdates = false;
    }

    partial void OnStrokeThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.StrokeThickness = value;
        _onChanged();
    }

    partial void OnCornerRadiusChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.CornerRadius = value;
        _onChanged();
    }
}
