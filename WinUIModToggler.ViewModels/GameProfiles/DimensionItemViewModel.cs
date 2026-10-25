using System;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public partial class DimensionItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string Key { get; }
    public string Name { get; }
    public Selection<StringSelectionOption> Selection { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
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
