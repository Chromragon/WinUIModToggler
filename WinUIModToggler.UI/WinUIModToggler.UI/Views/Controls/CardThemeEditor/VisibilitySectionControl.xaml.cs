using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class VisibilitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial VisibilitySectionViewModel? ViewModel { get; set; }

    public VisibilitySectionControl()
    {
        this.InitializeComponent();
    }

    private void Configure_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } section)
            section.Configure?.Invoke(section);
    }

    private void RemoveCondition_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: VisibilityConditionOption option })
            ViewModel?.RemoveCondition(option);
    }
}
