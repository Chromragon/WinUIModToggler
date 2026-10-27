using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class MarginSectionViewModel : ObservableObject
{
    private readonly CardSpacingThickness _margin;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial double Left { get; set; }

    [ObservableProperty]
    public partial double Top { get; set; }

    [ObservableProperty]
    public partial double Right { get; set; }

    [ObservableProperty]
    public partial double Bottom { get; set; }

    public MarginSectionViewModel(
        CardSpacingThickness margin,
        Action onChanged,
        string title = "Margin")
    {
        _margin = margin;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        Left = margin.Left;
        Top = margin.Top;
        Right = margin.Right;
        Bottom = margin.Bottom;
        _suppressUpdates = false;
    }

    partial void OnLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value)) return;
        _margin.Left = value;
        _onChanged();
    }

    partial void OnTopChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value)) return;
        _margin.Top = value;
        _onChanged();
    }

    partial void OnRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value)) return;
        _margin.Right = value;
        _onChanged();
    }

    partial void OnBottomChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value)) return;
        _margin.Bottom = value;
        _onChanged();
    }
}
