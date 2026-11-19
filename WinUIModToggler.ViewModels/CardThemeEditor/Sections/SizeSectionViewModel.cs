using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class SizeSectionViewModel : ObservableObject
{
    private readonly CardElementDefinition _model;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public bool IsAutoAllowed { get; }

    [ObservableProperty]
    public partial bool IsFixedWidth { get; set; }

    [ObservableProperty]
    public partial double WidthValue { get; set; }

    [ObservableProperty]
    public partial bool IsFixedHeight { get; set; }

    [ObservableProperty]
    public partial double HeightValue { get; set; }

    public SizeSectionViewModel(
        CardElementDefinition model,
        Action onChanged,
        bool isAutoAllowed = true,
        string title = "Size")
    {
        _model = model;
        _onChanged = onChanged;
        IsAutoAllowed = isAutoAllowed;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        IsFixedWidth = !isAutoAllowed || model.Width.HasValue;
        WidthValue = model.Width ?? 100.0;
        IsFixedHeight = !isAutoAllowed || model.Height.HasValue;
        HeightValue = model.Height ?? 40.0;
        _suppressUpdates = false;
    }

    partial void OnIsFixedWidthChanged(bool value)
    {
        if (_suppressUpdates)
            return;

        _model.Width = value ? WidthValue : null;
        _onChanged();
    }

    partial void OnWidthValueChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0)
            return;

        if (IsFixedWidth)
        {
            _model.Width = value;
            _onChanged();
        }
    }

    partial void OnIsFixedHeightChanged(bool value)
    {
        if (_suppressUpdates)
            return;

        _model.Height = value ? HeightValue : null;
        _onChanged();
    }

    partial void OnHeightValueChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0)
            return;

        if (IsFixedHeight)
        {
            _model.Height = value;
            _onChanged();
        }
    }
}
