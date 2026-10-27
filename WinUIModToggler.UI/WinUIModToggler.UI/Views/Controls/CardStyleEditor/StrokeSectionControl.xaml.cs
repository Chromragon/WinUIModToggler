using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class StrokeSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial StrokeSectionViewModel? ViewModel { get; set; }

    public StrokeSectionControl()
    {
        this.InitializeComponent();
    }
}
