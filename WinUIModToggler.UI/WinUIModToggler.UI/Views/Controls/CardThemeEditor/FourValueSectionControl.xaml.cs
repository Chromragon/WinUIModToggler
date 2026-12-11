using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class FourValueSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial FourValueEditorViewModel? ViewModel { get; set; }

    public FourValueSectionControl()
    {
        InitializeComponent();
    }
}
