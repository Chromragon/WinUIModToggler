using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class GameProfileSelector : DropDownButton
{
    [GeneratedDependencyProperty]
    public partial Selection<StringSelectionOption>? Selection { get; set; }

    public GameProfileSelector()
    {
        InitializeComponent();
    }

    private void GameFlyout_Opened(object? sender, object e)
    {
        SelectedGameContent.Opacity = 0.65;
    }

    private void GameFlyout_Closed(object? sender, object e)
    {
        SelectedGameContent.Opacity = 1;
    }
}
