using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Views.Pages.GameProfiles;
using WinUIModToggler.UI.Views.Pages.Main;
using WinUIModToggler.UI.Views.Pages.Settings;

namespace WinUIModToggler.UI.Services;

public sealed class AppNavigationService
{
    private readonly NavigationGraph _graph = new();
    private readonly Dictionary<AppRoute, NavigationPresentation> _presentation = new();
    private readonly BehaviorSubject<NavigationAction?> _actionStream = new(null);
    private readonly Subject<AppRoute> _completionStream = new();
    private readonly Subject<NavigationPresentationUpdate> _presentationChanged = new();
    private readonly Dictionary<(AppRoute Source, AppRoute Target), List<TransitionStep>> _transitionMap = new();
    private IDisposable? _activeRouteSubscription;

    public IObservable<NavigationAction> ActionFired => _actionStream
        .Where(action => action is not null)
        .Select(action => action!);

    public IObservable<NavigationPresentationUpdate> PresentationChanged =>
        _presentationChanged.AsObservable();

    public AppRoute CurrentView => _actionStream.Value?.Target ?? AppRoute.Browse;

    public NavigationGraph Graph => _graph;

    public IReadOnlyList<AppRoute> TopLevelHubs => _graph.TopLevelHubs;

    public AppNavigationService()
    {
        RegisterTransitionMatrix();
        RegisterDefaultPresentation();
    }

    public Type GetPageType(AppRoute view) => _graph.GetPageType(view);

    public AppRoute? GetViewFromPageType(Type pageType) => _graph.GetViewFromPageType(pageType);

    public IReadOnlyList<NavigationNode> GetPath(AppRoute view) => _graph.GetPath(view);

    public IReadOnlyList<NavigationNode> GetDescendants(AppRoute view, bool includeSelf = false) =>
        _graph.GetDescendants(view, includeSelf);

    public int GetDepth(AppRoute view) => _graph.GetDepth(view);

    public bool Contains(AppRoute view) => _graph.Contains(view);

    public NavigationPresentation GetPresentation(AppRoute view) => EnsurePresentation(view);

    public IObservable<NavigationPresentation> Presentation(AppRoute view) =>
        Observable.Defer(() => PresentationChanged
            .Where(update => update.View == view)
            .Select(update => update.Presentation)
            .StartWith(GetPresentation(view)));

    public void SetPresentation(AppRoute view, NavigationPresentation presentation)
    {
        _presentation[view] = presentation;
        _presentationChanged.OnNext(new NavigationPresentationUpdate(view, presentation));
    }

    public void UpdatePresentation(AppRoute view, Action<NavigationPresentation> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        var presentation = EnsurePresentation(view);
        update(presentation);
        _presentationChanged.OnNext(new NavigationPresentationUpdate(view, presentation));
    }

    /// <summary>
    /// Called by routed pages when their XAML has loaded enough for the next queued navigation step.
    /// </summary>
    public void NotifyPageReady(AppRoute loadedView)
    {
        _completionStream.OnNext(loadedView);
    }

    public void NavigateTo(AppRoute target, object? payload = null)
    {
        AppRoute source = CurrentView;
        if (source == target)
        {
            return;
        }

        _activeRouteSubscription?.Dispose();

        if (!_transitionMap.TryGetValue((source, target), out var steps))
        {
            steps = CalculateRoute(source, target);
        }

        if (steps.Count == 0)
        {
            return;
        }

        var stepPipelines = steps.Select(step =>
            Observable.Defer(() =>
            {
                _actionStream.OnNext(new NavigationAction(step.View, source, payload));

                return _completionStream
                    .Where(completedView => completedView == step.View)
                    .Take(1)
                    .Timeout(TimeSpan.FromSeconds(2.5))
                    .Catch<AppRoute, TimeoutException>(_ => Observable.Return(step.View))
                    .Delay(TimeSpan.FromMilliseconds(step.DelayMs));
            }));

        _activeRouteSubscription = stepPipelines
            .Concat()
            .ObserveOn(SynchronizationContext.Current ?? new SynchronizationContext())
            .Subscribe(
                _ => { },
                onCompleted: () => { _activeRouteSubscription?.Dispose(); });
    }

    public List<TransitionStep> CalculateRoute(AppRoute current, AppRoute target)
    {
        var steps = new List<TransitionStep>();

        if (_graph.TopLevelHubs.Contains(target))
        {
            steps.Add(new TransitionStep(target));
            return steps;
        }

        var currentParent = _graph.GetParent(current)?.View;
        var targetParent = _graph.GetParent(target)?.View;

        if (currentParent is not null && currentParent == targetParent)
        {
            steps.Add(new TransitionStep(target));
            return steps;
        }

        var currentPath = _graph.GetPath(current).Select(node => node.View).ToList();
        var targetPath = _graph.GetPath(target).Select(node => node.View).ToList();

        int lowestCommonAncestorIndex = -1;
        for (int i = 0; i < Math.Min(currentPath.Count, targetPath.Count); i++)
        {
            if (currentPath[i] == targetPath[i])
            {
                lowestCommonAncestorIndex = i;
                continue;
            }

            break;
        }

        int startSelectionIndex = lowestCommonAncestorIndex + 1;

        if (startSelectionIndex >= targetPath.Count && lowestCommonAncestorIndex != -1)
        {
            steps.Add(new TransitionStep(target));
            return steps;
        }

        for (int i = startSelectionIndex; i < targetPath.Count; i++)
        {
            steps.Add(new TransitionStep(targetPath[i]));
        }

        return steps;
    }

    public void Dispose()
    {
        _activeRouteSubscription?.Dispose();
        _actionStream.Dispose();
        _completionStream.OnCompleted();
        _completionStream.Dispose();
        _presentationChanged.OnCompleted();
        _presentationChanged.Dispose();
    }

    private void RegisterTransitionMatrix()
    {
        // Custom route overrides can live here if the graph-derived route ever needs a special case.

        // Route overrides for navigating to/from CharacterModDetails via ModsCoordinator

        // From CharacterModDetails to sibling mod tabs within ModsCoordinator
        _transitionMap[(AppRoute.CharacterModDetails, AppRoute.CharacterMods)] =
        [
            new TransitionStep(AppRoute.ModsCoordinator),
            new TransitionStep(AppRoute.CharacterMods)
        ];

        _transitionMap[(AppRoute.CharacterModDetails, AppRoute.OtherMods)] =
        [
            new TransitionStep(AppRoute.ModsCoordinator),
            new TransitionStep(AppRoute.OtherMods)
        ];

        _transitionMap[(AppRoute.CharacterModDetails, AppRoute.UnresolvedMods)] =
        [
            new TransitionStep(AppRoute.ModsCoordinator),
            new TransitionStep(AppRoute.UnresolvedMods)
        ];
    }

    private void RegisterDefaultPresentation()
    {
        SetInitialPresentation(AppRoute.Browse, "Browse");
        SetInitialPresentation(AppRoute.Enabled, "Enabled");
        SetInitialPresentation(AppRoute.Loadouts, "Loadouts");
        SetInitialPresentation(AppRoute.SettingsCoordinator, "Settings");
        SetInitialPresentation(AppRoute.AppSettings, "App Settings");
        SetInitialPresentation(AppRoute.GameProfilesCoordinator, "Game Profiles");
        SetInitialPresentation(AppRoute.GameProfiles, "Game Profiles");
        SetInitialPresentation(AppRoute.GameProfileDetails, "Game Profile");
        SetInitialPresentation(AppRoute.Dimensions, "Dimensions");
        SetInitialPresentation(AppRoute.Characters, "Characters");
        SetInitialPresentation(AppRoute.CharacterDetails, "Character");
        SetInitialPresentation(AppRoute.ModsCoordinator, "Mods");
        SetInitialPresentation(AppRoute.CharacterModDetails, "Character Mod");
    }

    private void SetInitialPresentation(AppRoute view, string label)
    {
        _presentation[view] = new NavigationPresentation { Label = label };
    }

    private NavigationPresentation EnsurePresentation(AppRoute view)
    {
        if (!_presentation.TryGetValue(view, out var presentation))
        {
            presentation = new NavigationPresentation();
            _presentation[view] = presentation;
        }

        return presentation;
    }
}

    public record TransitionStep(AppRoute View, int DelayMs = 0);

    public enum AppRoute
    {
        // Main coordinator
        Browse,
        Enabled,
        Loadouts,

        // Settings coordinator
        SettingsCoordinator,
        AppSettings,

        // Game Profiles coordinator
        GameProfilesCoordinator,
        GameProfiles,
        GameProfileDetails,
        Dimensions,
        Characters,
        CharacterDetails,
            // Mods Coordinator
            ModsCoordinator,
            CharacterMods,
            OtherMods,
            UnresolvedMods,
        CharacterModDetails,
    }

/// <summary>
/// Holds the complete intent of a navigation request.
/// </summary>
public sealed class NavigationAction
    {
        public AppRoute Target { get; }
        public AppRoute? Source { get; }
        public object? Payload { get; }
        public Guid ExecutionId { get; } = Guid.NewGuid();

        public NavigationAction(AppRoute target, AppRoute? source = null, object? payload = null)
        {
            Target = target;
            Source = source;
            Payload = payload;
        }

        /// <summary>
        /// Helper to extract strongly-typed payload data safely.
        /// </summary>
        public T? GetPayload<T>() where T : class => Payload as T;
    }

public sealed class NavigationGraph
{
    // 🎯 Define the explicit app startup landing target
    public AppRoute InitialTarget => AppRoute.Browse;

    // Defines the navigation topology used to calculate paths between routes.
    // This represents how navigation flows through the application, not which
    // coordinator is responsible for handling each route.
    private static readonly NavigationNode[] RootRoutes =
    [
        new NavigationNode(
            AppRoute.Browse,
            typeof(BrowsePage)),

        new NavigationNode(
            AppRoute.Enabled,
            typeof(EnabledPage)),

        //new NavigationNode(
        //    AppRoute.Loadouts,
        //    typeof(LoadoutsPage)),

        new NavigationNode(
            AppRoute.SettingsCoordinator,
            typeof(SettingsCoordinatorPage))
            .WithChildren(
                new NavigationNode(
                    AppRoute.AppSettings,
                    typeof(AppSettingsPage)),
                new NavigationNode(
                    AppRoute.GameProfilesCoordinator,
                    typeof(GameProfilesCoordinatorPage))
                    .WithChildren(
                        new NavigationNode(
                            AppRoute.GameProfiles,
                            typeof(GameProfilesPage))
                            .WithChildren(
                                new NavigationNode(
                                    AppRoute.GameProfileDetails,
                                    typeof(GameProfileDetailsPage)))))
                                    //.WithChildren(
                                    //    new NavigationNode(
                                    //        AppRoute.Dimensions,
                                    //        typeof(DimensionsPage)),

                                    //    new NavigationNode(
                                    //        AppRoute.Characters,
                                    //        typeof(CharactersPage))
                                    //        .WithChildren(
                                    //            new NavigationNode(
                                    //                AppRoute.CharacterDetails,
                                    //                typeof(CharacterDetailsPage))
                                    //        ),

                                    //    new NavigationNode(
                                    //        AppRoute.ModsCoordinator,
                                    //        typeof(ModsCoordinatorPage))
                                    //        .WithChildren(
                                    //            new NavigationNode(
                                    //                AppRoute.CharacterMods,
                                    //                typeof(CharacterModsPage))
                                    //                .WithChildren(
                                    //                    new NavigationNode(
                                    //                        AppRoute.CharacterModDetails,
                                    //                        typeof(CharacterModDetailsPage))
                                    //                ),

                                    //            new NavigationNode(
                                    //                AppRoute.OtherMods,
                                    //                typeof(OtherModsPage)),

                                    //            new NavigationNode(
                                    //                AppRoute.UnresolvedMods,
                                    //                typeof(UnresolvedModsPage))
                                    //        )))))
    ];

    private readonly Dictionary<AppRoute, NavigationNode> _nodes = new();
    private readonly Dictionary<Type, AppRoute> _viewsByPageType = new();

    public IReadOnlyList<AppRoute> TopLevelHubs { get; }

    public NavigationGraph()
    {
        // Dynamically extract top-level hubs straight from our root branch definitions
        TopLevelHubs = RootRoutes.Select(n => n.View).ToList();

        foreach (var branch in RootRoutes)
        {
            IndexNode(branch);
        }
    }

    public bool Contains(AppRoute view) => _nodes.ContainsKey(view);

    public NavigationNode GetNode(AppRoute view)
    {
        if (_nodes.TryGetValue(view, out var node)) return node;
        throw new InvalidOperationException($"Navigation view is not registered in the graph: {view}");
    }

    public Type GetPageType(AppRoute view) => GetNode(view).PageType;

    public NavigationNode? GetParent(AppRoute view) => _nodes.TryGetValue(view, out var node) ? node.Parent : null;

    public AppRoute? GetViewFromPageType(Type pageType) => _viewsByPageType.TryGetValue(pageType, out var view) ? view : null;

    public int GetDepth(AppRoute view) => GetPath(view).Count;

    public IReadOnlyList<NavigationNode> GetPath(AppRoute view)
    {
        var path = new List<NavigationNode>();
        var current = GetNode(view);

        while (current is not null)
        {
            path.Insert(0, current);
            current = current.Parent;
        }

        return path;
    }

    public IReadOnlyList<NavigationNode> GetDescendants(AppRoute view, bool includeSelf = false)
    {
        var root = GetNode(view);
        var descendants = new List<NavigationNode>();

        if (includeSelf) descendants.Add(root);
        foreach (var child in root.Children) AddDescendants(child, descendants);

        return descendants;
    }

    private void IndexNode(NavigationNode node)
    {
        if (_nodes.ContainsKey(node.View))
        {
            throw new InvalidOperationException($"Navigation view is registered more than once: {node.View}");
        }

        _nodes[node.View] = node;
        _viewsByPageType[node.PageType] = node.View;

        foreach (var child in node.Children)
        {
            IndexNode(child);
        }
    }

    private static void AddDescendants(NavigationNode node, List<NavigationNode> descendants)
    {
        descendants.Add(node);
        foreach (var child in node.Children) AddDescendants(child, descendants);
    }
}

public sealed record NavigationPresentationUpdate(
    AppRoute View,
    NavigationPresentation Presentation);

public sealed class NavigationPresentation
{
    public string? Label { get; set; }
    public IconElement? Icon { get; set; }
    public string? Subtitle { get; set; }
    public int? Badge { get; set; }
}
