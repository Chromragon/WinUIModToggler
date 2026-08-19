using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Characters;

public partial class DimensionItemViewModel
{
    public string Key { get; }
    public string Name { get; }

    public Selection<SelectionOption<string>> Selection { get; }

    public DimensionItemViewModel(
        string key,
        string name,
        Action<string, SelectionOption<string>> onSelectionChanged)
    {
        Key = key;
        Name = name;

        Selection = new Selection<SelectionOption<string>>((selectionOption) => onSelectionChanged.Invoke(key, selectionOption!));
    }
}