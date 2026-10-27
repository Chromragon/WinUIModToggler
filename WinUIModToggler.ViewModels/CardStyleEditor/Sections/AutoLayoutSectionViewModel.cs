using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class AutoLayoutSectionViewModel : ObservableObject
{
    private readonly CardStackElement? _stackModel;
    private readonly CardSpacingThickness _padding;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public bool HasStackDirectionAndSpacing { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSpacingEnabled))]
    public partial int OrientationIndex { get; set; }

    public bool IsSpacingEnabled => OrientationIndex != (int)CardStackOrientation.Frame;

    [ObservableProperty]
    public partial double Spacing { get; set; }

    [ObservableProperty]
    public partial bool ScaleToFit { get; set; }

    [ObservableProperty]
    public partial double PaddingLeft { get; set; }

    [ObservableProperty]
    public partial double PaddingTop { get; set; }

    [ObservableProperty]
    public partial double PaddingRight { get; set; }

    [ObservableProperty]
    public partial double PaddingBottom { get; set; }

    public AutoLayoutSectionViewModel(
        CardStackElement stackModel,
        Action onChanged,
        string title = "Auto Layout")
    {
        _stackModel = stackModel;
        _padding = stackModel.Padding;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;
        HasStackDirectionAndSpacing = true;

        _suppressUpdates = true;
        OrientationIndex = (int)stackModel.Orientation;
        Spacing = stackModel.Spacing;
        ScaleToFit = stackModel.ScaleToFit;
        PaddingLeft = _padding.Left;
        PaddingTop = _padding.Top;
        PaddingRight = _padding.Right;
        PaddingBottom = _padding.Bottom;
        _suppressUpdates = false;
    }

    public AutoLayoutSectionViewModel(
        CardSpacingThickness padding,
        Action onChanged,
        string title = "Padding")
    {
        _padding = padding;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;
        HasStackDirectionAndSpacing = false;

        _suppressUpdates = true;
        PaddingLeft = _padding.Left;
        PaddingTop = _padding.Top;
        PaddingRight = _padding.Right;
        PaddingBottom = _padding.Bottom;
        _suppressUpdates = false;
    }

    partial void OnOrientationIndexChanged(int value)
    {
        if (_suppressUpdates || _stackModel is null || value < 0 || value > 2)
            return;

        _stackModel.Orientation = (CardStackOrientation)value;
        _onChanged();
    }

    partial void OnSpacingChanged(double value)
    {
        if (_suppressUpdates || _stackModel is null || double.IsNaN(value) || value < 0)
            return;

        _stackModel.Spacing = value;
        _onChanged();
    }

    partial void OnScaleToFitChanged(bool value)
    {
        if (_suppressUpdates || _stackModel is null)
            return;

        _stackModel.ScaleToFit = value;
        _onChanged();
    }

    partial void OnPaddingLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Left = value;
        _onChanged();
    }

    partial void OnPaddingTopChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Top = value;
        _onChanged();
    }

    partial void OnPaddingRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Right = value;
        _onChanged();
    }

    partial void OnPaddingBottomChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _padding.Bottom = value;
        _onChanged();
    }
}
