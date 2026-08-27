using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Views.Controls.Common;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class GameProfilesCoordinatorPage : Page
{
    private readonly AppNavigationService _navService;
    private IDisposable? _navigationSubscription;
    private IDisposable? _presentationSubscription;

    // 💾 Minimalistic cache keeping track of context payloads for backward/forward navigation state
    private readonly Dictionary<AppRoute, object?> _parameterCache = new();

    private static readonly NavigationMap NavigationMap = new(
    new Dictionary<AppRoute, string>
    {
        [AppRoute.GameProfiles] = "GameProfiles",
        [AppRoute.GameProfileDetails] = "GameProfileDetails",
        [AppRoute.Dimensions] = "Dimensions",
        [AppRoute.Characters] = "Characters",
        [AppRoute.CharacterDetails] = "CharacterDetails",
        [AppRoute.ModsCoordinator] = "ModsCoordinator",
        [AppRoute.CharacterModDetails] = "CharacterModDetails"
    });

    public GameProfilesCoordinatorPage()
    {
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        this.InitializeComponent();

        ContentFrame.Navigated += ShellFrame_Navigated;
        BreadcrumbHeader.ItemClicked += BreadcrumbHeader_ItemClicked;
        Unloaded += GameProfilesCoordinatorPage_Unloaded;
    }

    private void GameProfilesCoordinatorPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        _navigationSubscription?.Dispose();
        _presentationSubscription?.Dispose();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        SubscribeToNavigation();
        SubscribeToPresentationUpdates();

        _navService.NotifyPageReady(AppRoute.GameProfilesCoordinator);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        // TODO: Should notify on navigation from here?
    }

    // ==========================================
    // 🔄 REACTIVE SUB-ROUTING PIPELINE
    // ==========================================
    private void SubscribeToNavigation()
    {
        _navigationSubscription?.Dispose();

        _navigationSubscription = _navService.ActionFired
            .WhereTargetBelongsTo(NavigationMap.Routes)
            .ObserveOnWinUI()
            .Subscribe(HandleNavigation);
    }

    private void HandleNavigation(NavigationAction action)
    {
        NavigateToInnerView(action.Target, action.Payload);
    }

    private void SubscribeToPresentationUpdates()
    {
        _presentationSubscription?.Dispose();

        _presentationSubscription = _navService.PresentationChanged
            .Where(update => NavigationMap.Routes.Contains(update.View))
            .ObserveOnWinUI()
            .Subscribe(HandlePresentationUpdate);
    }

    private void HandlePresentationUpdate(
    NavigationPresentationUpdate update)
    {
        if (ContentFrame.CurrentSourcePageType is not Type currentPageType)
        {
            return;
        }

        if (_navService.GetViewFromPageType(currentPageType) is not AppRoute currentView)
        {
            return;
        }

        var activePath = _navService
            .GetPath(currentView)
            .Select(node => node.View);

        if (activePath.Contains(update.View))
        {
            UpdateBreadcrumbs(currentView);
        }
    }

    private void NavigateToInnerView(AppRoute target, object? parameter)
    {
        var pageType = _navService.GetPageType(target);

        // 💾 Cache the incoming parameter parameter context for this destination node.
        // If navigation was triggered backward through a breadcrumb click with a null payload,
        // we preserve the last valid cached context instead of overwriting it.
        if (parameter is not null)
        {
            _parameterCache[target] = parameter;
        }
        else if (_parameterCache.TryGetValue(target, out var cachedParam))
        {
            parameter = cachedParam;
        }

        if (ContentFrame.CurrentSourcePageType == pageType) return;

        NavigationTransitionInfo transitionInfo;

        if (ContentFrame.CurrentSourcePageType == null)
        {
            transitionInfo = new SuppressNavigationTransitionInfo();
        }
        else
        {
            int currentDepth = (BreadcrumbHeader.ItemsSource is List<string> currentCrumbs) ? currentCrumbs.Count : 1;
            int targetDepth = _navService.GetDepth(target);

            var effect = targetDepth > currentDepth
                ? SlideNavigationTransitionEffect.FromRight
                : SlideNavigationTransitionEffect.FromLeft;

            transitionInfo = new SlideNavigationTransitionInfo { Effect = effect };
        }

        ContentFrame.Navigate(pageType, parameter, transitionInfo);
    }

    // ==========================================
    // 🪵 BREADCRUMBS & COMPLIANCE PIPELINE
    // ==========================================
    private void ShellFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (_navService.GetViewFromPageType(e.SourcePageType) is AppRoute loadedView)
        {
            UpdateBreadcrumbs(loadedView);
            _navService.NotifyPageReady(loadedView);
        }
    }

    private void UpdateBreadcrumbs(AppRoute view)
    {
        var pathNodes = _navService.GetPath(view);
        var crumbs = new List<string>();

        foreach (var node in pathNodes)
        {
            if (node.View == AppRoute.SettingsCoordinator || node.View == AppRoute.GameProfilesCoordinator) continue;

            string displayLabel = _navService.GetPresentation(node.View).Label ?? node.View.ToString();
            crumbs.Add(displayLabel);
        }

        BreadcrumbHeader.ItemsSource = crumbs;
    }

    private void BreadcrumbHeader_ItemClicked(object? sender, SettingsBreadcrumbHeaderItemClickedEventArgs e)
    {
        if (ContentFrame.CurrentSourcePageType is not Type currentType) return;

        var currentView = _navService.GetViewFromPageType(currentType);
        if (!currentView.HasValue) return;

        var pathNodes = _navService.GetPath(currentView.Value)
            .Where(n => n.View != AppRoute.SettingsCoordinator && n.View != AppRoute.GameProfilesCoordinator)
            .ToList();

        if (e.Index >= 0 && e.Index < pathNodes.Count)
        {
            var targetView = pathNodes[e.Index].View;

            // 🔍 Check if we have a historically cached parameter for this parent target view level
            _parameterCache.TryGetValue(targetView, out var cachedContext);

            // Re-fire navigation targeting the selected level with its original historical parameters intact
            _navService.NavigateTo(targetView, cachedContext);
        }
    }
}