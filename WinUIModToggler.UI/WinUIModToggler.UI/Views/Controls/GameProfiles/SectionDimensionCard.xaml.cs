using CommunityToolkit.GeneratedDependencyProperty;
using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class SectionDimensionCard : SettingsCard
{
    [GeneratedDependencyProperty]
    public partial DimensionItemViewModel? ViewModel { get; set; }

    public SectionDimensionCard()
    {
        this.InitializeComponent();
    }
}
