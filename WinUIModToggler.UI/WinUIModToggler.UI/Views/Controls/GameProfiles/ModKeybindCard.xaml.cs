using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Threading.Tasks;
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

    private async void EditShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ModShortcutViewModel shortcut })
            await ShowEditorAsync(shortcut);
    }

    private async void AddShortcut_Click(object sender, RoutedEventArgs e) =>
        await ShowEditorAsync(null);

    private async Task ShowEditorAsync(ModShortcutViewModel? shortcut)
    {
        if (ViewModel is not { } action)
            return;

        var modal = App.Services.GetRequiredService<ModalService>();
        await modal.ShowAsync(new ModShortcutModalContent(action.CreateEditor(shortcut), modal.CloseAsync));
    }
}
