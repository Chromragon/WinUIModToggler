using System;
using System.Collections.Generic;
using System.Linq;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Models.Navigation;

public sealed class NavigationMap
{
    private readonly IReadOnlyDictionary<AppRoute, string> _tags;
    private readonly IReadOnlyDictionary<string, AppRoute> _routes;

    public IEnumerable<AppRoute> Routes => _tags.Keys;

    public NavigationMap(
        IReadOnlyDictionary<AppRoute, string> tags)
    {
        _tags = tags;

        _routes = tags.ToDictionary(
            pair => pair.Value,
            pair => pair.Key,
            StringComparer.OrdinalIgnoreCase);
    }

    public string GetTag(AppRoute route)
        => _tags[route];

    public AppRoute GetRoute(string tag)
        => _routes[tag];
}
