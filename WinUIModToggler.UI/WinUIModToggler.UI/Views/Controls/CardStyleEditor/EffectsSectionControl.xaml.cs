using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardStyleEditor;

public sealed partial class EffectsSectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial EffectsSectionViewModel? ViewModel { get; set; }

    public EffectsSectionControl()
    {
        this.InitializeComponent();
    }
}
