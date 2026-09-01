using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;
using CommunityToolkit.GeneratedDependencyProperty;
using CommunityToolkit.WinUI;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterDimensionCard : SettingsCard
{
    [GeneratedDependencyProperty]
    public partial DimensionItemViewModel? ViewModel { get; set; }

    public CharacterDimensionCard()
    {
        this.InitializeComponent();
    }
}