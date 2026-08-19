using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.UIPrimitives.Models;

public partial class SelectionOption<T> : ObservableObject
{
    public T Value { get; }

    [ObservableProperty]
    public partial string Label { get; set; }

    public string? IconPath { get; }

    public SelectionOption(
        T value,
        string label,
        string? iconPath = null)
    {
        Value = value;
        Label = label;
        IconPath = iconPath;
    }
}

// Concrete type required for XAML x:DataType support.
// XAML cannot directly use the open generic SelectionOption<string> type.
public sealed partial class StringSelectionOption
    : SelectionOption<string>
{
    public StringSelectionOption(
        string value,
        string label,
        string? iconPath = null)
        : base(value, label, iconPath)
    {
    }
}