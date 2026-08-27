using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Threading.Tasks;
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
        Loaded += MainPage_Loaded;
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

    private async void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        await Task.Delay(400);

        MainContentPresenter.Content = new MainCoordinatorPage();

        GameProfileSelector.Visibility = Visibility.Visible;

        var animation = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(500))
        };

        Storyboard.SetTarget(animation, GameProfileSelector);
        Storyboard.SetTargetProperty(animation, "Opacity");

        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);

        storyboard.Begin();
    }
}
