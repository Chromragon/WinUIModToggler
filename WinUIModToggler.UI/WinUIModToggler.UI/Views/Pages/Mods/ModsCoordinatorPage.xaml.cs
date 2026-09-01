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

namespace WinUIModToggler.UI.Views.Pages.Mods;

public sealed partial class ModsCoordinatorPage : Page
{
    public ModsPageViewModel ViewModel { get; }
    private AppNavigationService NavService { get; }
    private static readonly NavigationMap NavigationMap = new(
        new Dictionary<AppRoute, string>
        {
            [AppRoute.CharacterMods] = "Character",
            [AppRoute.OtherMods] = "Other",
            [AppRoute.UnresolvedMods] = "Unresolved"
        });

    private IDisposable? _navigationSubscription;

    public ModsCoordinatorPage()
    {
        ViewModel = App.Services.GetRequiredService<ModsPageViewModel>();
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Unloaded += ModsCoordinatorPage_Unloaded;
        ContentFrame.Navigated += ContentFrame_Navigated;
    }

    private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (NavService.GetViewFromPageType(e.SourcePageType) is AppRoute loadedView)
        {
            NavService.NotifyPageReady(loadedView);
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is not NavigationContext context)
            return;

        ViewModel.Initialize(context.GameProfileId);

        SubscribeToNavigation();
    }

    private void ModsCoordinatorPage_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        _navigationSubscription?.Dispose();
        _navigationSubscription = null;

        ViewModel.Dispose();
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
        NavigateToInnerView(action.Target, action.Payload);
    }

    private void NavigateToInnerView(
        AppRoute route,
        object? parameter)
    {
        SyncNavigationSelection(route);

        var pageType = NavService.GetPageType(route);

        if (ContentFrame.CurrentSourcePageType == pageType)
        {
            NavService.NotifyPageReady(route);
            return;
        }

        ContentFrame.Navigate(
            pageType,
            parameter);
    }

    private void SyncNavigationSelection(AppRoute route)
    {
        var tag = NavigationMap.GetTag(route);

        var targetItem = nvSample.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(
                item => item.Tag?.ToString() == tag);

        if (targetItem is not null &&
            nvSample.SelectedItem != targetItem)
        {
            nvSample.SelectedItem = targetItem;
        }
    }

    private void NavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item ||
            item.Tag is not string tag)
        {
            return;
        }

        var route = NavigationMap.GetRoute(tag);

        if (NavService.CurrentView == route)
            return;

        NavService.NavigateTo(
            route,
            new NavigationContext
            {
                GameProfileId = ViewModel.GameProfileId
            });
    }
}