using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.Services.Maps;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Pages;

public sealed partial class MainPage : Page
{
    public AppNavigationService NavService { get; }
    public MainPageViewModel ViewModel { get; }

    public MainPage()
    {
        ViewModel = App.Services.GetRequiredService<MainPageViewModel>();
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();
    }

    private void AppNavigationView_SelectionChanged(
            NavigationView sender,
            NavigationViewSelectionChangedEventArgs args)
    {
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
