using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class ImageSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial ImageSectionViewModel? ViewModel { get; set; }

    public ImageSectionControl()
    {
        this.InitializeComponent();
    }
}
