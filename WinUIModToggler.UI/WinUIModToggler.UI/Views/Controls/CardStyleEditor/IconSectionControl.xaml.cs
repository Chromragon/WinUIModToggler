using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class IconSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial IconSectionViewModel? ViewModel { get; set; }

    public IconSectionControl()
    {
        this.InitializeComponent();
    }
}
