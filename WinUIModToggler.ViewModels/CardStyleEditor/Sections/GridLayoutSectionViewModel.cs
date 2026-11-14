using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class GridLayoutSectionViewModel : ObservableObject
{
    private readonly CardRootElement _element;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial double ColumnSpacing { get; set; }

    [ObservableProperty]
    public partial double RowSpacing { get; set; }

    [ObservableProperty]
    public partial int ItemsJustificationIndex { get; set; }

    public GridLayoutSectionViewModel(
        CardRootElement element,
        Action onChanged,
        string title = "Grid Layout")
    {
        _element = element;
        _onChanged = onChanged;
        Title = title.ToUpperInvariant();

        _suppressUpdates = true;
        ColumnSpacing = _element.GridColumnSpacing;
        RowSpacing = _element.GridRowSpacing;
        ItemsJustificationIndex = (int)_element.GridItemsJustification;
        _suppressUpdates = false;
    }

    partial void OnColumnSpacingChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _element.GridColumnSpacing = value;
        _onChanged();
    }

    partial void OnRowSpacingChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _element.GridRowSpacing = value;
        _onChanged();
    }

    partial void OnItemsJustificationIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 5) return;
        _element.GridItemsJustification = (CardGridItemsJustification)value;
        _onChanged();
    }
}
