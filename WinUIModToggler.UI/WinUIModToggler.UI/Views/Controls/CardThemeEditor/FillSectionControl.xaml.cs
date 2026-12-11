using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class FillSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial FillSectionViewModel? ViewModel { get; set; }

    public FillSectionControl()
    {
        this.InitializeComponent();
    }

    private void AddGradientStop_Click(object sender, RoutedEventArgs e) => ViewModel?.AddGradientStop();

    private void RemoveGradientStop_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GradientStopViewModel stop })
            ViewModel?.RemoveGradientStop(stop);
    }
}
