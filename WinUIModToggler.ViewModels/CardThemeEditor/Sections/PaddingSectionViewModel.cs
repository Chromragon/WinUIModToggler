using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class PaddingSectionViewModel : ObservableObject
{
    private readonly CardSpacingThickness _padding;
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

    public PaddingSectionViewModel(
        CardSpacingThickness padding,
        Action onChanged,
        string title = "Padding")
    {
        _padding = padding;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        Left = padding.Left;
        Top = padding.Top;
        Right = padding.Right;
        Bottom = padding.Bottom;
        _suppressUpdates = false;
    }

    partial void OnLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Left = value;
        _onChanged();
    }

    partial void OnTopChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Top = value;
        _onChanged();
    }

    partial void OnRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Right = value;
        _onChanged();
    }

    partial void OnBottomChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Bottom = value;
        _onChanged();
    }
}
