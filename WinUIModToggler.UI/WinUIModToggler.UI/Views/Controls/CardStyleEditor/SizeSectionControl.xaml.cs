using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class SizeSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial SizeSectionViewModel? ViewModel { get; set; }

    public SizeSectionControl()
    {
        this.InitializeComponent();
    }
}
