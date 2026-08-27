using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class MainCoordinatorPage : Page
{
    private static readonly NavigationMap NavigationMap = new(
        new Dictionary<AppRoute, string>
        {
            [AppRoute.Browse] = "Browse",
            [AppRoute.Enabled] = "Enabled",
            [AppRoute.Loadouts] = "Loadouts",
            [AppRoute.SettingsCoordinator] = "Settings"
        });

    private static readonly Dictionary<AppRoute, AppRoute> RouteRedirects = new()
    {
        [AppRoute.SettingsCoordinator] = AppRoute.AppSettings
    };

    private IDisposable? _navigationSubscription;

    public AppNavigationService NavService { get; }

    public MainCoordinatorPage()
    {
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Loaded += MainCoordinatorPage_Loaded;
        Unloaded += MainCoordinatorPage_Unloaded;
    }

    private async void MainCoordinatorPage_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= MainCoordinatorPage_Loaded;

        await Task.Delay(500);

        Frame.Navigate(NavService.GetPageType(AppRoute.Browse));
        SyncNavigationSelection(AppRoute.Browse);

        SubscribeToNavigation();
    }

    private void MainCoordinatorPage_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        _navigationSubscription?.Dispose();
        _navigationSubscription = null;
    }

    private void SubscribeToNavigation()
    {
        _navigationSubscription?.Dispose();

        _navigationSubscription = NavService.ActionFired
            .WhereTargetBelongsTo(NavigationMap.Routes)
            .ObserveOnWinUI()
            .Subscribe(HandleNavigation);
    }

    private void HandleNavigation(NavigationAction action)
    {
        SyncNavigationSelection(action.Target);

        var pageType = NavService.GetPageType(action.Target);

        Frame.Navigate(
            pageType,
            action.Payload);
    }

    private void SyncNavigationSelection(AppRoute route)
    {
        var tag = NavigationMap.GetTag(route);

        var targetItem = AppNavigationView.MenuItems
            .OfType<NavigationViewItem>()
            .Concat(
                AppNavigationView.FooterMenuItems
                    .OfType<NavigationViewItem>())
            .First(item => item.Tag?.ToString() == tag);

        var selectedItem =
            (NavigationViewItem)AppNavigationView.SelectedItem;

        if (selectedItem != targetItem)
        {
            AppNavigationView.SelectedItem = targetItem;
        }
    }

    private void AppNavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item ||
            item.Tag is not string tag)
        {
            return;
        }

        var requestedRoute = NavigationMap.GetRoute(tag);

        // Resolve coordinator/top-level routes to their concrete landing routes
        var targetRoute = RouteRedirects.TryGetValue(requestedRoute, out var resolvedRoute)
            ? resolvedRoute
            : requestedRoute;

        // Prevent redundant navigation if we are already on that exact view
        if (NavService.CurrentView == targetRoute)
        {
            return;
        }

        NavService.NavigateTo(targetRoute);
    }
}