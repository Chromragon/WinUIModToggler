using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Extensions;

public static class RxNavigationExtensions
{
    /// <summary>
    /// Filters the stream to only trigger when a specific view target is requested.
    /// </summary>
    public static IObservable<NavigationAction> WhereTargetIs(this IObservable<NavigationAction> source, AppRoute view)
    {
        return source.Where(action => action.Target == view);
    }

    /// <summary>
    /// Filters the stream down to an array of views handled by a specific UI hub container.
    /// </summary>
    public static IObservable<NavigationAction> WhereTargetBelongsTo(this IObservable<NavigationAction> source, params AppRoute[] views)
    {
        var viewSet = new HashSet<AppRoute>(views);
        return source.Where(action => viewSet.Contains(action.Target));
    }
}
