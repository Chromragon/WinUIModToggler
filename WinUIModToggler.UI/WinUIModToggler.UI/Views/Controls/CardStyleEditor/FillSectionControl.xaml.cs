using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class FillSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial FillSectionViewModel? ViewModel { get; set; }

    public FillSectionControl()
    {
        this.InitializeComponent();
    }
}
