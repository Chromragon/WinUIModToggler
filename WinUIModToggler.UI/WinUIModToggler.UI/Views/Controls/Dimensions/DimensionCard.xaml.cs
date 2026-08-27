using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Dimensions;

namespace WinUIModToggler.UI.Views.Controls.Dimensions;

public sealed partial class DimensionCard : SettingsExpander
{
    private DimensionViewModel ViewModel => (DataContext as DimensionViewModel)!;

    public DimensionCard()
    {
        this.InitializeComponent();
    }
}