using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModShortcutRow : UserControl
{
    [GeneratedDependencyProperty]
    public partial ModShortcutViewModel? ViewModel { get; set; }

    public ModShortcutRow()
    {
        InitializeComponent();
    }

    private async void EditShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } shortcut)
            return;

        var modal = App.Services.GetRequiredService<ModalService>();
        await modal.ShowAsync(new ModShortcutModalContent(shortcut.CreateEditor(), modal.CloseAsync));
    }

    private void RemoveShortcutFlyout_Opened(object? sender, object e) => RemoveShortcutError.IsOpen = false;

    private async void RemoveShortcutConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } shortcut)
            await SettingsFormFlyout.RunAsync(shortcut.RemoveAsync, RemoveShortcutFlyout, (Button)sender, RemoveShortcutError);
    }
}
