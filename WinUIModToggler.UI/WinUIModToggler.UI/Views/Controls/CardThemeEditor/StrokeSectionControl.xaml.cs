using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class StrokeSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial StrokeSectionViewModel? ViewModel { get; set; }

    public StrokeSectionControl()
    {
        this.InitializeComponent();
    }
}
