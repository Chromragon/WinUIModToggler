using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class IconSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial IconSectionViewModel? ViewModel { get; set; }

    public IconSectionControl()
    {
        this.InitializeComponent();
    }
}
