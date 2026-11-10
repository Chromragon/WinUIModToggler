using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class PaddingSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial PaddingSectionViewModel? ViewModel { get; set; }

    public PaddingSectionControl()
    {
        this.InitializeComponent();
    }
}
