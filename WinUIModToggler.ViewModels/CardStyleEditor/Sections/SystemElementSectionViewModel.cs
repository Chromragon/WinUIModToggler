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
    public partial bool IsEnveloping { get; set; }

    [ObservableProperty]
    public partial double OuterOffset { get; set; } = 4.0;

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
        IsEnveloping = systemElement.IsEnveloping;
        OuterOffset = systemElement.OuterOffset > 0 ? systemElement.OuterOffset : 4.0;
        _suppressUpdates = false;
    }

    partial void OnStrokeThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.StrokeThickness = value;
        _onChanged();
    }

    partial void OnIsEnvelopingChanged(bool value)
    {
        if (_suppressUpdates) return;
        _systemElement.IsEnveloping = value;
        _onChanged();
    }

    partial void OnOuterOffsetChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.OuterOffset = value;
        _onChanged();
    }
}
