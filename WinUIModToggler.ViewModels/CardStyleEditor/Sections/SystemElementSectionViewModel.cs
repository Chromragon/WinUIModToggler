using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class SystemElementSectionViewModel : ObservableObject
{
    private readonly CardSystemElement _systemElement;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial double StrokeThickness { get; set; }

    [ObservableProperty]
    public partial string BrightColorHex { get; set; } = "#F7D905";

    [ObservableProperty]
    public partial string DimColorHex { get; set; } = "#566112";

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
        BrightColorHex = systemElement.ActiveBorderBrightColorHex;
        DimColorHex = systemElement.ActiveBorderDimColorHex;
        _suppressUpdates = false;
    }

    partial void OnStrokeThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.StrokeThickness = value;
        _onChanged();
    }

    partial void OnBrightColorHexChanged(string value)
    {
        if (_suppressUpdates) return;
        _systemElement.ActiveBorderBrightColorHex = value;
        _onChanged();
    }

    partial void OnDimColorHexChanged(string value)
    {
        if (_suppressUpdates) return;
        _systemElement.ActiveBorderDimColorHex = value;
        _onChanged();
    }
}
