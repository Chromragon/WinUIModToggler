using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class AlignmentSectionViewModel : ObservableObject
{
    private readonly Action<CardHorizontalAlignment> _setHorizontal;
    private readonly Action<CardVerticalAlignment> _setVertical;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial int HorizontalAlignmentIndex { get; set; }

    [ObservableProperty]
    public partial int VerticalAlignmentIndex { get; set; }

    public AlignmentSectionViewModel(
        CardHorizontalAlignment initialHorizontal,
        CardVerticalAlignment initialVertical,
        Action<CardHorizontalAlignment> setHorizontal,
        Action<CardVerticalAlignment> setVertical,
        Action onChanged,
        string title = "Alignment")
    {
        _setHorizontal = setHorizontal;
        _setVertical = setVertical;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        HorizontalAlignmentIndex = (int)initialHorizontal;
        VerticalAlignmentIndex = (int)initialVertical;
        _suppressUpdates = false;
    }

    public static AlignmentSectionViewModel ForElement(
        CardElementDefinition element,
        Action onChanged,
        string title = "Alignment")
    {
        return new AlignmentSectionViewModel(
            element.HorizontalAlignment,
            element.VerticalAlignment,
            h => element.HorizontalAlignment = h,
            v => element.VerticalAlignment = v,
            onChanged,
            title);
    }

    public static AlignmentSectionViewModel ForRootContent(
        CardRootElement root,
        Action onChanged,
        string title = "Content Alignment")
    {
        return new AlignmentSectionViewModel(
            root.ContentHorizontalAlignment,
            root.ContentVerticalAlignment,
            h => root.ContentHorizontalAlignment = h,
            v => root.ContentVerticalAlignment = v,
            onChanged,
            title);
    }

    public static AlignmentSectionViewModel ForStackContent(
        CardStackElement stack,
        Action onChanged,
        string title = "Content Alignment")
    {
        return new AlignmentSectionViewModel(
            stack.ContentHorizontalAlignment,
            stack.ContentVerticalAlignment,
            h => stack.ContentHorizontalAlignment = h,
            v => stack.ContentVerticalAlignment = v,
            onChanged,
            title);
    }

    partial void OnHorizontalAlignmentIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 3)
            return;

        _setHorizontal((CardHorizontalAlignment)value);
        _onChanged();
    }

    partial void OnVerticalAlignmentIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 3)
            return;

        _setVertical((CardVerticalAlignment)value);
        _onChanged();
    }
}
