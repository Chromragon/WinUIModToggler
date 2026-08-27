using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.ModManagement;

namespace WinUIModToggler.UI.Views.Controls.ModManagement;

public sealed partial class ModLinksCard : SettingsExpander
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(ModLinksViewModel),
            typeof(ModLinksCard),
            new PropertyMetadata(null));

    public ModLinksViewModel ViewModel
    {
        get => (ModLinksViewModel)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public ModLinksCard()
    {
        InitializeComponent();
    }

    private void AddLinkFlyout_Opened(object sender, object e)
    {
        ViewModel.AddLinkForm.Reset();
    }

    private async void AddLinkConfirm_Click(
        object sender,
        RoutedEventArgs e)
    {
        AddLinkFlyout.Hide();
        await ViewModel.AddLinkForm.SubmitAsync();
    }
}