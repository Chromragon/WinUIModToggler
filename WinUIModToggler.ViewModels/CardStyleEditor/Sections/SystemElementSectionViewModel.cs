using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class SystemElementSectionViewModel : ObservableObject
{
    private readonly CardSystemElement _systemElement;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public bool IsActiveBorder => _systemElement.ElementType == CardElementType.ActiveBorder;
    public bool IsNavButton => _systemElement.ElementType is CardElementType.PrevButton or CardElementType.NextButton;

    [ObservableProperty]
    public partial double StrokeThickness { get; set; }

    [ObservableProperty]
    public partial double FontSize { get; set; }

    public SystemElementSectionViewModel(
        CardSystemElement systemElement,
        Action onChanged,
        string title = "System Element")
    {
        _systemElement = systemElement;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        StrokeThickness = systemElement.StrokeThickness;
        FontSize = systemElement.FontSize;
        _suppressUpdates = false;
    }

    partial void OnStrokeThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.StrokeThickness = value;
        _onChanged();
    }

    partial void OnFontSizeChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value <= 0) return;
        _systemElement.FontSize = value;
        _onChanged();
    }
}
