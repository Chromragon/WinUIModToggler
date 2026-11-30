using Microsoft.UI.Xaml.Controls;
using CommunityToolkit.GeneratedDependencyProperty;
using CommunityToolkit.WinUI;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class SectionDimensionCard : UserControl
{
    [GeneratedDependencyProperty]
    public partial DimensionItemViewModel? ViewModel { get; set; }

    public SectionDimensionCard()
    {
        this.InitializeComponent();
    }
}
