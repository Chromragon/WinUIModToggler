using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridShadowVisibility
{
    private readonly ItemsRepeater _repeater;
    private readonly ScrollView _scrollView;
    private readonly DispatcherQueueTimer _scrollTimer;
    private readonly HashSet<ModCard> _pendingCards = new();
    private Rect? _viewport;
    private bool _hasCardShadows;
    private bool _layoutPending;
    private bool _refreshAll;

    public ModGridShadowVisibility(ItemsRepeater repeater, ScrollView scrollView)
    {
        _repeater = repeater;
        _scrollView = scrollView;
        _scrollTimer = repeater.DispatcherQueue.CreateTimer();
        _scrollTimer.Interval = TimeSpan.FromMilliseconds(50);
        _scrollTimer.IsRepeating = false;
        _scrollTimer.Tick += (_, _) => SyncShadows();

        scrollView.StateChanged += (_, _) =>
        {
            if (scrollView.State == ScrollingInteractionState.Idle)
                SyncShadows();
        };

        repeater.Loaded += (_, _) => SyncShadows();
        repeater.SizeChanged += (_, _) => QueueLayoutCheck();
        repeater.ElementPrepared += (_, args) => QueueLayoutCheck(args.Element as ModCard);
        repeater.ElementIndexChanged += (_, args) => QueueLayoutCheck(args.Element as ModCard);
        repeater.ElementClearing += (_, args) =>
        {
            if (args.Element is ModCard card)
                _pendingCards.Remove(card);
        };
        repeater.Unloaded += (_, _) =>
        {
            _viewport = null;
            CancelPendingChecks();
        };
    }

    public void UpdateTheme(CardRootElement root)
    {
        _hasCardShadows = HasCardShadows(root);
        if (_hasCardShadows)
            QueueLayoutCheck();
        else
            CancelPendingChecks();
    }

    public void UpdateViewport(Rect viewport)
    {
        _viewport = viewport;
        if (!_hasCardShadows)
            return;

        // Sample the latest viewport without restarting the timer on every scroll event.
        if (_scrollView.State == ScrollingInteractionState.Idle)
            SyncShadows();
        else if (!_scrollTimer.IsRunning)
            _scrollTimer.Start();
    }

    private void QueueLayoutCheck(ModCard? card = null)
    {
        if (!_hasCardShadows || _viewport is null)
            return;

        // Recycled cards can still have the previous row's slot until arrange finishes.
        if (card is null)
            _refreshAll = true;
        else if (!_refreshAll)
            _pendingCards.Add(card);

        if (!_layoutPending)
        {
            _layoutPending = true;
            _repeater.LayoutUpdated += OnLayoutUpdated;
        }
    }

    private void OnLayoutUpdated(object? sender, object e)
    {
        _repeater.LayoutUpdated -= OnLayoutUpdated;
        _layoutPending = false;
        if (_refreshAll)
            SyncShadows();
        else if (_viewport is { } viewport)
            foreach (var card in _pendingCards)
                SyncCard(card, viewport);

        _pendingCards.Clear();
        _refreshAll = false;
    }

    private void CancelPendingChecks()
    {
        _scrollTimer.Stop();
        if (_layoutPending)
            _repeater.LayoutUpdated -= OnLayoutUpdated;
        _layoutPending = false;
        _pendingCards.Clear();
        _refreshAll = false;
    }

    private void SyncShadows()
    {
        _scrollTimer.Stop();
        if (!_hasCardShadows || _viewport is not { } viewport)
            return;

        foreach (var card in ModCardTransitionProvider.GetRealizedCards(_repeater))
            SyncCard(card, viewport);
    }

    private static void SyncCard(ModCard card, Rect viewport)
    {
        var slot = LayoutInformation.GetLayoutSlot(card);
        if (slot.Height <= 0)
            return;

        // Use the repeater's row bounds so every card crosses the cutoff together.
        card.SetShadowsOutsideViewport(viewport.Width <= 0 || viewport.Height <= 0 ||
            slot.Bottom <= viewport.Top || slot.Top >= viewport.Bottom);
    }

    private static bool HasCardShadows(CardElementDefinition element) =>
        element is ICardShadowElement { ShadowEnabled: true } || element.Children.Any(HasCardShadows);
}
