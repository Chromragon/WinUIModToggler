using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModKeybindCard : SettingsExpander
{
    [GeneratedDependencyProperty]
    public partial ModKeybindActionViewModel? ViewModel { get; set; }

    public ModKeybindCard()
    {
        InitializeComponent();
    }

    private void EditShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ModShortcutViewModel shortcut } button)
            ShowEditor(button, shortcut);
    }

    private void AddShortcut_Click(object sender, RoutedEventArgs e) =>
        ShowEditor((Button)sender, null);

    private void ShowEditor(Button anchor, ModShortcutViewModel? shortcut)
    {
        if (ViewModel is not { } action)
            return;

        var draft = action.CreateEditor(shortcut);
        var flyout = new Flyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        var content = new ModShortcutFlyoutContent(draft, flyout);
        flyout.Content = content;
        flyout.Opened += (_, _) => content.FocusRecorder();
        flyout.ShowAt(anchor);
    }
}
