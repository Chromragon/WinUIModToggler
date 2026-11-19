using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class PaddingSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial PaddingSectionViewModel? ViewModel { get; set; }

    public PaddingSectionControl()
    {
        this.InitializeComponent();
    }
}
