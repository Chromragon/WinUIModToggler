using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Linq;
using WinUIModToggler.UI.Extensions;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class AppSettingsCoordinatorPage : Page
{
    private static readonly AppRoute[] Routes = [AppRoute.AppSettings, AppRoute.ColorPresets];
    private readonly AppNavigationService _navigation = App.Services.GetRequiredService<AppNavigationService>();
    private IDisposable? _subscription;

    public AppSettingsCoordinatorPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _subscription ??= _navigation.ActionFired.WhereTargetBelongsTo(Routes)
                .ObserveOnWinUI().Subscribe(Navigate);
        };
        Unloaded += (_, _) =>
        {
            _subscription?.Dispose();
            _subscription = null;
        };
        ContentFrame.Navigated += (_, args) =>
        {
            if (_navigation.GetViewFromPageType(args.SourcePageType) is not { } route)
                return;

            BreadcrumbHeader.ItemsSource = BreadcrumbRoutes(route)
                .Select(node => _navigation.GetPresentation(node).Label ?? node.ToString()).ToArray();
            _navigation.NotifyPageReady(route);
        };
        BreadcrumbHeader.ItemClicked += (_, args) =>
        {
            if (ContentFrame.CurrentSourcePageType is { } pageType &&
                _navigation.GetViewFromPageType(pageType) is { } route)
            {
                var crumbs = BreadcrumbRoutes(route);
                if (args.Index >= 0 && args.Index < crumbs.Length)
                    _navigation.NavigateTo(crumbs[args.Index]);
            }
        };
    }

    private void Navigate(NavigationAction action)
    {
        var pageType = _navigation.GetPageType(action.Target);
        if (ContentFrame.CurrentSourcePageType == pageType)
            return;

        NavigationTransitionInfo transition = ContentFrame.CurrentSourcePageType is null
            ? new SuppressNavigationTransitionInfo()
            : new SlideNavigationTransitionInfo
            {
                Effect = action.Target == AppRoute.AppSettings
                    ? SlideNavigationTransitionEffect.FromLeft : SlideNavigationTransitionEffect.FromRight
            };
        ContentFrame.Navigate(pageType, action.Payload, transition);
    }

    private AppRoute[] BreadcrumbRoutes(AppRoute route) =>
        _navigation.GetPath(route).Select(node => node.View).Where(Routes.Contains).ToArray();
}
