using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class ImageSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial ImageSectionViewModel? ViewModel { get; set; }

    public ImageSectionControl()
    {
        this.InitializeComponent();
    }
}
