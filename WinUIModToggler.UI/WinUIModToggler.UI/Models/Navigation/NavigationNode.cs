using System;
using System.Collections.Generic;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Models.Navigation;

public sealed class NavigationNode
{
    public AppRoute View { get; }

    public Type PageType { get; }

    public NavigationNode? Parent { get; private set; }

    public List<NavigationNode> Children { get; } = [];

    public NavigationNode(AppRoute view, Type pageType)
    {
        View = view;
        PageType = pageType;
    }

    public NavigationNode WithChildren(params NavigationNode[] children)
    {
        foreach (var child in children)
        {
            child.Parent = this;
            Children.Add(child);
        }

        return this;
    }
}
