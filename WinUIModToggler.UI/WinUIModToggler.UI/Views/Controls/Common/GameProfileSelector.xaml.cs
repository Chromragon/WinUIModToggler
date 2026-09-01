using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class GameProfileSelector : UserControl
{
    [GeneratedDependencyProperty]
    public partial Selection<StringSelectionOption>? Selection { get; set; }

    public GameProfileSelector()
    {
        InitializeComponent();
    }
}