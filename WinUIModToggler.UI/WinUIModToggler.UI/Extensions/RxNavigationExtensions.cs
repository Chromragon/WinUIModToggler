using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Extensions;

public static class RxNavigationExtensions
{
    public static IObservable<NavigationAction> WhereTargetBelongsTo(
        this IObservable<NavigationAction> source,
        IEnumerable<AppRoute> routes)
    {
        var routeSet = routes.ToHashSet();

        return source.Where(action => routeSet.Contains(action.Target));
    }

    public static IObservable<NavigationAction> WhereTargetBelongsTo(
        this IObservable<NavigationAction> source,
        params AppRoute[] routes)
    {
        return source.WhereTargetBelongsTo(
            (IEnumerable<AppRoute>)routes);
    }
}
