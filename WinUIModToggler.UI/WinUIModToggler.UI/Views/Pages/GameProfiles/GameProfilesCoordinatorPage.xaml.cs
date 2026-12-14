using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        [AppRoute.NamespaceDetails] = "NamespaceDetails",
        [AppRoute.Dimensions] = "Dimensions",
        [AppRoute.SectionDetails] = "SectionDetails",
        [AppRoute.Characters] = "Characters",
        [AppRoute.CharacterDetails] = "CharacterDetails",
        [AppRoute.Mods] = "Mods",
        [AppRoute.UnresolvedMods] = "UnresolvedMods",
        [AppRoute.ModDetails] = "ModDetails"
    });

    public GameProfilesCoordinatorPage()
    {
        _navService = App.Services.GetRequiredService<AppNavigationService>();

        this.InitializeComponent();

        ContentFrame.Navigated += ShellFrame_Navigated;
        BreadcrumbHeader.ItemClicked += BreadcrumbHeader_ItemClicked;
        Loaded += GameProfilesCoordinatorPage_Loaded;
        Unloaded += GameProfilesCoordinatorPage_Unloaded;
    }

    private void GameProfilesCoordinatorPage_Loaded(object sender, RoutedEventArgs e)
    {
        SubscribeToNavigation();
        SubscribeToPresentationUpdates();
    }

    private void GameProfilesCoordinatorPage_Unloaded(object? sender, RoutedEventArgs e)
    {
        _navigationSubscription?.Dispose();
        _presentationSubscription?.Dispose();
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
            .Subscribe(NavigateToInnerView);
    }

    private void SubscribeToPresentationUpdates()
    {
        _presentationSubscription?.Dispose();

        _presentationSubscription = _navService.PresentationChanged
            .Where(update => NavigationMap.Routes.Contains(update.View))
            .ObserveOnWinUI()
            .Subscribe(HandlePresentationUpdate);
    }

    private void HandlePresentationUpdate(NavigationPresentationUpdate update)
    {
        if (ContentFrame.CurrentSourcePageType is not Type currentPageType)
            return;

        if (_navService.GetViewFromPageType(currentPageType) is not AppRoute currentView)
            return;

        UpdateBreadcrumbs(currentView);
    }

    private void NavigateToInnerView(NavigationAction action)
    {
        var target = action.Target;
        var parameter = action.Payload;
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

        var currentPageType = ContentFrame.CurrentSourcePageType;
        if (currentPageType == pageType) return;

        // Kill scrollbars on outgoing page so they don't slide across the screen during transition
        if (ContentFrame.Content is DependencyObject currentContent)
        {
            HideScrollBars(currentContent);
        }

        // The enclosing frame handles the entrance when the request starts outside Game Profiles.
        bool enteringFromOutside = action.Source is AppRoute source
            && !_navService.GetPath(source).Any(node => node.View == AppRoute.GameProfilesCoordinator);

        NavigationTransitionInfo transitionInfo;
        if (enteringFromOutside
            || currentPageType is null
            || _navService.GetViewFromPageType(currentPageType) is not AppRoute currentRoute)
        {
            transitionInfo = new SuppressNavigationTransitionInfo();
        }
        else
        {
            int currentDepth = _navService.GetDepth(currentRoute);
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
        var crumbs = _navService
            .GetPath(view)
            .Where(node => NavigationMap.Routes.Contains(node.View))
            .Select(node =>
                _navService.GetPresentation(node.View).Label
                ?? node.View.ToString())
            .ToList();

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

    private static void HideScrollBars(DependencyObject root)
    {
        if (root is ScrollViewer sv)
        {
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        }
        else if (root is ListViewBase lvb)
        {
            ScrollViewer.SetVerticalScrollBarVisibility(lvb, ScrollBarVisibility.Hidden);
            ScrollViewer.SetHorizontalScrollBarVisibility(lvb, ScrollBarVisibility.Hidden);
        }

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            HideScrollBars(VisualTreeHelper.GetChild(root, i));
        }
    }
}