using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.UI.Views.TemplateSelectors;

public sealed partial class GameProfileSelectionTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SelectedGameProfileTemplate { get; set; }
    public DataTemplate? NoGameProfileTemplate { get; set; }

    protected override DataTemplate SelectTemplateCore(
        object item,
        DependencyObject container)
    {
        return item is StringSelectionOption
            ? SelectedGameProfileTemplate!
            : NoGameProfileTemplate!;
    }
}