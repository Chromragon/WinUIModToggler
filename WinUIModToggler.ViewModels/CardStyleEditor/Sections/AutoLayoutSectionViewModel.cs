using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class AutoLayoutSectionViewModel : ObservableObject
{
    private readonly CardStackElement _stackModel;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSpacingEnabled))]
    public partial int OrientationIndex { get; set; }

    public bool IsSpacingEnabled => OrientationIndex != (int)CardStackOrientation.Frame;

    [ObservableProperty]
    public partial double Spacing { get; set; }

    [ObservableProperty]
    public partial bool ScaleToFit { get; set; }

    public AutoLayoutSectionViewModel(
        CardStackElement stackModel,
        Action onChanged,
        string title = "Auto Layout")
    {
        _stackModel = stackModel;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        OrientationIndex = (int)stackModel.Orientation;
        Spacing = stackModel.Spacing;
        ScaleToFit = stackModel.ScaleToFit;
        _suppressUpdates = false;
    }

    partial void OnOrientationIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 2)
            return;

        _stackModel.Orientation = (CardStackOrientation)value;
        _onChanged();
    }

    partial void OnSpacingChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0)
            return;

        _stackModel.Spacing = value;
        _onChanged();
    }

    partial void OnScaleToFitChanged(bool value)
    {
        if (_suppressUpdates)
            return;

        _stackModel.ScaleToFit = value;
        _onChanged();
    }
}
