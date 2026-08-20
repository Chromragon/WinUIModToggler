using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class MainPage : Page
{
    public MainPageViewModel ViewModel { get; }

    public MainPage()
    {
        ViewModel = App.Services.GetRequiredService<MainPageViewModel>();
        InitializeComponent();
    }

    private void GameProfilesList_ItemClick(
    object sender,
    ItemClickEventArgs e)
    {
        if (e.ClickedItem is StringSelectionOption option)
        {
            ViewModel.SelectGameProfile(option);
        }

        //GameFlyout.Hide();
    }
}
