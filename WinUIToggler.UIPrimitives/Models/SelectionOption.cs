using CommunityToolkit.Mvvm.ComponentModel;
using WinRT;

namespace WinUIModToggler.UIPrimitives.Models;

public partial class SelectionOption<T> : ObservableObject
{
    [ObservableProperty]
    public partial T Value { get; set; }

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

// Concrete XAML-facing type required for x:Bind/AOT generated property metadata.
// XAML cannot directly use the open generic SelectionOption<T> type.
[GeneratedBindableCustomProperty] // Generates bindable property metadata required by XAML/AOT.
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