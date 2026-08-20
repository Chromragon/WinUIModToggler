using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class MainCoordinatorPage : Page
{
    public AppNavigationService NavService { get; }

    public MainCoordinatorPage()
    {
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        // Start with the default top-level page.
        ContentFrame.Navigate(NavService.GetPageType(AppRoute.Browse));
    }

    private void AppNavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is AppRoute route)
        {
            NavigateTo(route);
        }
    }

    private void NavigateTo(AppRoute route)
    {
        
    }
}