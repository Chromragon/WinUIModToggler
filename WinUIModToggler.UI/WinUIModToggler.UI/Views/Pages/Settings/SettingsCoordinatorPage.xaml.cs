using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Linq;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class SettingsCoordinatorPage : Page
{
    private static readonly NavigationMap NavigationMap = new(
        new Dictionary<AppRoute, string>
        {
            [AppRoute.AppSettings] = "AppSettings",
            [AppRoute.GameProfilesCoordinator] = "GameProfilesCoordinator"
        });

    private IDisposable? _navigationSubscription;

    public AppNavigationService NavService { get; }

    public SettingsCoordinatorPage()
    {
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += SettingsCoordinatorPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        SubscribeToNavigation();

        NavService.NotifyPageReady(AppRoute.SettingsCoordinator);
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

                Frame.Navigate(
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

        var route = NavigationMap.GetRoute(tag);
        route = ResolveNavigationTarget(route);

        if (NavService.CurrentView == route)
        {
            return;
        }

        NavService.NavigateTo(route);
    }
}