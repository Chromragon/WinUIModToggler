using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModKeybindCard : UserControl
{
    [GeneratedDependencyProperty]
    public partial ModKeybindActionViewModel? ViewModel { get; set; }

    public ModKeybindCard()
    {
        InitializeComponent();
    }

    private async void AddShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } action)
            return;

        var modal = App.Services.GetRequiredService<ModalService>();
        await modal.ShowAsync(new ModShortcutModalContent(action.CreateEditor(null), modal.CloseAsync));
    }
}
