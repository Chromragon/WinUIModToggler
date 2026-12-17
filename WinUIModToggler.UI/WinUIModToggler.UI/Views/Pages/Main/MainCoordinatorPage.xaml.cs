using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class MainCoordinatorPage : Page
{
    public MainPageViewModel ViewModel { get; }

    public AppNavigationService NavService { get; }

    private static readonly bool EnablePreviewWarmup = true;

    private static readonly NavigationMap NavigationMap = new(
        new Dictionary<AppRoute, string>
        {
            [AppRoute.Browse] = "Browse",
            [AppRoute.Selection] = "Selection",
            [AppRoute.Presets] = "Presets",
            [AppRoute.SettingsCoordinator] = "Settings"
        });

    private static readonly Dictionary<AppRoute, AppRoute> RouteRedirects = new()
    {
        [AppRoute.SettingsCoordinator] = AppRoute.GameProfiles
    };
    private IDisposable? _navigationSubscription;
    private IDisposable? _previewWarmupSubscription;
    private Action? _pendingGameProfileChange;

    internal FrameworkElement TitleBarDragRegion => TitleBarDragArea;
    internal (double Width, double Height) PageViewportSize => (ContentFrame.ActualWidth, ContentFrame.ActualHeight);

    private readonly AppRoute? _startupRoute;

    public MainCoordinatorPage() : this(null)
    {
    }

    internal MainCoordinatorPage(AppRoute? startupRoute)
    {
        _startupRoute = startupRoute;
        ViewModel = App.Services.GetRequiredService<MainPageViewModel>();
        NavService = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();

        Loaded += MainCoordinatorPage_Loaded;
        Unloaded += MainCoordinatorPage_Unloaded;
        ContentFrame.Navigated += ContentFrame_Navigated;
        GameProfileSelector.ProfileRequested += GameProfileSelector_ProfileRequested;
    }

    internal void SetTitleBarInsets(double left, double right)
    {
        TitleBarLeftInset.Width = new GridLength(left);
        TitleBarRightInset.Width = new GridLength(right);
    }

    internal void SetTitleBarActive(bool active) => GameProfileSelector.SetWindowActive(active);

    private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (NavService.GetViewFromPageType(e.SourcePageType) is AppRoute loadedView)
        {
            NavService.NotifyPageReady(loadedView);
        }
    }

    private async void MainCoordinatorPage_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= MainCoordinatorPage_Loaded;
        GameProfileSelector.Visibility = Visibility.Visible;
        await Task.Delay(400);

        SubscribeToNavigation();
        if (_startupRoute is { } target)
        {
            NavService.NavigateTo(target);
        }
        else
        {
            var initialRoute = NavService.Graph.InitialTarget;
            ContentFrame.Navigate(NavService.GetPageType(initialRoute));
            SyncNavigationSelection(initialRoute);
        }

        SubscribeToPreviewWarmup();
    }

    private void GameProfileSelector_ProfileRequested(object? sender, StringSelectionOption? option)
    {
        var selection = ViewModel.GameProfileSelection;
        bool changePending = _pendingGameProfileChange is not null;
        if (!changePending && ReferenceEquals(selection.SelectedOption, option))
            return;

        _pendingGameProfileChange = () =>
        {
            if (option is null || selection.Options.Contains(option))
                selection.SelectedOption = option;
        };

        if (changePending)
            return;

        switch (ContentFrame.Content)
        {
            case SelectionPage selectionPage when selectionPage.IsLoaded:
                selectionPage.AnimateGameProfileChange(ApplyPendingGameProfile);
                break;
            case BrowsePage browsePage when browsePage.IsLoaded:
                browsePage.AnimateGameProfileChange(ApplyPendingGameProfile);
                break;
            case PresetsPage presetsPage when presetsPage.IsLoaded:
                presetsPage.AnimateGameProfileChange(ApplyPendingGameProfile);
                break;
            default:
                ApplyPendingGameProfile();
                break;
        }
    }

    private void ApplyPendingGameProfile()
    {
        var change = _pendingGameProfileChange;
        _pendingGameProfileChange = null;
        change?.Invoke();
    }

    private void SubscribeToPreviewWarmup()
    {
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        var cache = App.Services.GetRequiredService<PreviewImageCacheService>();
        var nextRender = Observable.FromEventPattern<EventHandler<object>, object>(
                handler => CompositionTarget.Rendering += handler,
                handler => CompositionTarget.Rendering -= handler)
            .Take(1);

        _previewWarmupSubscription = runtime.ProfileSelectionMods
            .ObserveOnWinUI()
            .Where(selection => ReferenceEquals(selection.Profile, runtime.CurrentGameProfile))
            // Evict even when the next profile has no cards to request images.
            .Do(_ => cache.SyncActiveProfile())
            .Select(selection =>
            {
                if (!EnablePreviewWarmup || selection.Profile is not { } profile || selection.Mods.Count == 0)
                    return Observable.Empty<Unit>();

                return nextRender.SelectMany(_ => Observable.FromAsync(cancellationToken =>
                    WarmPreviewCacheAsync(cache, profile, selection.Mods, cancellationToken)));
            })
            .Switch()
            .Subscribe();
    }

    private async Task WarmPreviewCacheAsync(
        PreviewImageCacheService cache, GameProfile profile, IReadOnlyList<ParsedMod> mods, CancellationToken cancellationToken)
    {
        try
        {
            await cache.WarmProfilePreviewsAsync(DispatcherQueue, profile, mods, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Couldn't warm previews: {ex.Message}");
        }
    }

    private void MainCoordinatorPage_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        _previewWarmupSubscription?.Dispose();
        _previewWarmupSubscription = null;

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

        ContentFrame.Navigate(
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
        // A deep route also selects the hub that contains it.
        if (NavService.GetPath(NavService.CurrentView).Any(node => node.View == requestedRoute))
            return;

        var targetRoute = RouteRedirects.TryGetValue(requestedRoute, out var resolvedRoute)
            ? resolvedRoute
            : requestedRoute;
        NavService.NavigateTo(targetRoute);
    }
}
