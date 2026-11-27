using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class ModLinkCard : SettingsCard
{
    [GeneratedDependencyProperty]
    public partial ModLinkViewModel? ViewModel { get; set; }

    public event EventHandler<string>? OperationFailed;

    public ModLinkCard()
    {
        InitializeComponent();
    }

    private void EditLinkFlyout_Opened(object? sender, object e)
    {
        if (ViewModel is { } link)
        {
            link.EditLinkForm.Fields.DisplayName.Value = link.DisplayName;
            link.EditLinkForm.Fields.Url.Value = link.Url;
            link.EditLinkForm.AcceptChanges();
            link.EditLinkForm.Reset();
        }

        EditLinkSaveError.IsOpen = false;
    }

    private async void EditLinkConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } link)
            await SettingsFormFlyout.SubmitAsync(link.EditLinkForm, EditLinkFlyout, (Button)sender, EditLinkSaveError);
    }

    private void DeleteLinkFlyout_Opened(object? sender, object e) => DeleteLinkError.IsOpen = false;

    private async void DeleteLinkConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } link)
            await SettingsFormFlyout.RunAsync(link.Delete, DeleteLinkFlyout, (Button)sender, DeleteLinkError);
    }

    private async void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } link)
            return;

        try
        {
            if (!Uri.TryCreate(link.Url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !await Launcher.LaunchUriAsync(uri))
            {
                OperationFailed?.Invoke(this, "Couldn't open the link. Check that it points to a web address.");
            }
        }
        catch (Exception ex)
        {
            OperationFailed?.Invoke(this, ex.Message);
        }
    }

    private void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } link)
            return;

        try
        {
            var data = new DataPackage();
            data.SetText(link.Url);
            Clipboard.SetContent(data);
        }
        catch (Exception ex)
        {
            OperationFailed?.Invoke(this, ex.Message);
        }
    }
}
