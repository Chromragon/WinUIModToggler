using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using WinUIModToggler.ViewModels.ModManagement;

namespace WinUIModToggler.UI.Views.Controls.ModManagement;

public sealed partial class ModLinkCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
       DependencyProperty.Register(
           nameof(ViewModel),
           typeof(ModLinkViewModel),
           typeof(ModLinkCard),
           new PropertyMetadata(null));

    public ModLinkViewModel ViewModel
    {
        get => (ModLinkViewModel)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public ModLinkCard()
    {
        InitializeComponent();
    }

    private void EditFlyout_Opened(object sender, object e)
    {
        ViewModel.EditLinkForm.Reset();
    }

    private async void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        var dataPackage = new DataPackage();
        dataPackage.SetText(ViewModel.Url);

        Clipboard.SetContent(dataPackage);
    }

    private async void EditConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditFlyout.Hide();
        await ViewModel.EditLinkForm.SubmitAsync();
    }

    private async void DeleteConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteFlyout.Hide();
        await ViewModel.Delete();
    }
}