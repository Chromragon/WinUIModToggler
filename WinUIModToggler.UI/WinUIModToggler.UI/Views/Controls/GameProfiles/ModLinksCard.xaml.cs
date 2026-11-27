using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModLinksCard : SettingsExpander
{
    [GeneratedDependencyProperty]
    public partial ModLinksViewModel? ViewModel { get; set; }

    public ModLinksCard()
    {
        InitializeComponent();
    }

    private void AddLinkFlyout_Opened(object? sender, object e)
    {
        if (ViewModel is { } viewModel)
            viewModel.AddLinkForm.Reset();

        AddLinkSaveError.IsOpen = false;
        LinkError.IsOpen = false;
    }

    private async void AddLinkConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel)
            await SettingsFormFlyout.SubmitAsync(viewModel.AddLinkForm, AddLinkFlyout, (Button)sender, AddLinkSaveError);
    }

    private void LinkCard_OperationFailed(object? sender, string message)
    {
        LinkError.Message = message;
        LinkError.IsOpen = true;
    }
}
