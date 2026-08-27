using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.Characters;

public partial class DimensionItemViewModel
{
    public string Key { get; }
    public string Name { get; }

    public Selection<StringSelectionOption> Selection { get; }

    public DimensionItemViewModel(
        string key,
        string name,
        Action<string, StringSelectionOption> onSelectionChanged)
    {
        Key = key;
        Name = name;

        Selection = new Selection<StringSelectionOption>((selectionOption) => onSelectionChanged.Invoke(key, selectionOption!));
    }
}