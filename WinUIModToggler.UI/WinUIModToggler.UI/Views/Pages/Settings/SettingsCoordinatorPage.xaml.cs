using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class SettingsCoordinatorPage : Page
{
    public AppNavigationService NavService { get; }
    private static readonly NavigationMap NavigationMap = new(
        new Dictionary<AppRoute, string>
        {
            [AppRoute.AppSettingsCoordinator] = "AppSettings",
            [AppRoute.GameProfilesCoordinator] = "GameProfilesCoordinator",
            [AppRoute.CardThemes] = "CardThemes"
        });

    private IDisposable? _navigationSubscription;

    public SettingsCoordinatorPage()
    {
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Loaded += SettingsCoordinatorPage_Loaded;
        Unloaded += SettingsCoordinatorPage_Unloaded;
        ContentFrame.Navigated += ContentFrame_Navigated;
    }

    private void ContentFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (NavService.GetViewFromPageType(e.SourcePageType) is AppRoute loadedView)
        {
            NavService.NotifyPageReady(loadedView);
        }
    }

    private void SettingsCoordinatorPage_Loaded(object sender, RoutedEventArgs e)
    {
        SubscribeToNavigation();
    }

    private void SettingsCoordinatorPage_Unloaded(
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
            .Subscribe(action =>
            {
                SyncNavigationSelection(action.Target);

                var pageType = NavService.GetPageType(action.Target);

                ContentFrame.Navigate(
                    pageType,
                    action.Payload);
            });
    }

    private void SyncNavigationSelection(AppRoute route)
    {
        var tag = NavigationMap.GetTag(route);
        var targetItem = SettingsNavigationView.MenuItems
            .OfType<NavigationViewItem>()
            .First(item => item.Tag?.ToString() == tag);

        var selectedItem = (NavigationViewItem)SettingsNavigationView.SelectedItem;

        if (selectedItem != targetItem)
        {
            SettingsNavigationView.SelectedItem = targetItem;
        }
    }

    private AppRoute ResolveNavigationTarget(AppRoute route)
    {
        return route switch
        {
            AppRoute.GameProfilesCoordinator => AppRoute.GameProfiles,
            AppRoute.AppSettingsCoordinator => AppRoute.AppSettings,
            _ => route
        };
    }

    private void SettingsNavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item ||
            item.Tag is not string tag)
        {
            return;
        }

        var requestedRoute = NavigationMap.GetRoute(tag);
        if (NavService.GetPath(NavService.CurrentView).Any(node => node.View == requestedRoute))
            return;

        NavService.NavigateTo(ResolveNavigationTarget(requestedRoute));
    }
}
