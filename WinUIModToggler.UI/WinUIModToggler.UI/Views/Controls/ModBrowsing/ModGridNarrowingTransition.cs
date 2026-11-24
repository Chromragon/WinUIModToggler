using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Windows.Foundation;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridNarrowingTransition(
    ItemsRepeater repeater, ScrollView scrollView, Canvas overlay,
    ModCardExitOverlay cardExits, ModCardTransitionProvider transitionProvider)
{
    private const double PositionTolerance = 0.5;
    private const long LayoutTimeoutMs = 250;

#if DEBUG
    private const long AnimationDelayMs = 3000;
    private long _animationNotBefore;
    private double _originalOverlayOpacity;
#endif

    private Dictionary<ModCardViewModel, int>? _previousIndices;
    private VisibleCard[] _previousCards = [];
    private ViewportFrame? _lastFrame;
    private long _layoutDeadline;
    private double _originalOpacity;
    private CompositionScopedBatch? _shrinkBatch;
    private HashSet<ModCardViewModel>? _anchorsDuringShrink;

    private HashSet<int> _capturedRealizedIndices = [];
    private string? _lastLayoutTrace;
    private Dictionary<ModCard, int>? _animationTraceCards;
    private long _animationTraceStart;
    private string? _lastUnscheduledCards;

    public bool TryBegin()
    {
        StopAnimationTrace();
        if (_anchorsDuringShrink is not null)
            Cancel("superseded during the viewport transition");

        if (_previousIndices is not null)
        {
            Debug.WriteLine("[BrowseNarrowing] Applying another narrowing while waiting for layout.");
            // Consecutive narrowings can still use the viewport the user last saw.
            StartLayoutWait();
            return true;
        }

        if (!repeater.IsLoaded || repeater.ItemsSourceView is not { } source ||
            GetViewport() is not { Width: > 0, Height: > 0 } viewport)
        {
            Debug.WriteLine("[BrowseNarrowing] Skipped capture because the viewport or item source was unavailable.");
            return false;
        }

        var visibleCards = GetVisibleCards(source, viewport, out _);
        TraceCapture(source, visibleCards);
        if (visibleCards.Length == 0)
        {
            Debug.WriteLine($"[BrowseNarrowing] Skipped capture with no visible cards. Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, items={source.Count}.");
            return false;
        }

        transitionProvider.BeginViewportLayoutChange();
        cardExits.Reset();

        _previousCards = visibleCards;
        _previousIndices = new Dictionary<ModCardViewModel, int>(source.Count);
        for (int index = 0; index < source.Count; index++)
        {
            if (source.GetAt(index) is ModCardViewModel mod)
                _previousIndices.TryAdd(mod, index);
        }

        // Hold the old viewport while the repeater realizes the new scroll range.
        var overlayVisual = ElementCompositionPreview.GetElementVisual(overlay);
        overlayVisual.Clip ??= overlayVisual.Compositor.CreateInsetClip();
        foreach (var entry in visibleCards)
        {
            var copy = ModCard.CreateExitCopy(entry.Mod, entry.Card.CurrentPreviewIndex);
            var bounds = entry.Bounds;
            copy.Width = bounds.Width;
            copy.Height = bounds.Height;
            Canvas.SetLeft(copy, bounds.X);
            Canvas.SetTop(copy, bounds.Y);
            overlay.Children.Add(copy);
            copy.Measure(new Size(bounds.Width, bounds.Height));
            copy.Arrange(bounds);
        }

        _originalOpacity = repeater.Opacity;
#if DEBUG
        _originalOverlayOpacity = overlay.Opacity;
#endif
        StartLayoutWait();
        CompositionTarget.Rendering += OnRendering;
        return true;
    }

    private void StartLayoutWait()
    {
        _lastFrame = null;
        long now = Environment.TickCount64;
        repeater.Opacity = 0;
#if DEBUG
        // Uncomment to preview the live grid before animating.
        // _animationNotBefore = now + AnimationDelayMs;
        if (_animationNotBefore > now)
        {
            overlay.Opacity = 0;
            repeater.Opacity = _originalOpacity;
            Debug.WriteLine($"[BrowseNarrowing] Showing the live grid for {AnimationDelayMs} ms before animation.");
        }
#endif
        _layoutDeadline = now + LayoutTimeoutMs;
    }

    public void Cancel(string reason)
    {
        StopAnimationTrace();
        if (_previousIndices is null)
            return;

        Debug.WriteLine($"[BrowseNarrowing] Canceled viewport transition ({reason}). Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}.");
        overlay.Children.Clear();
        RestoreRepeater();
    }

    private void RestoreRepeater()
    {
        CompositionTarget.Rendering -= OnRendering;
        if (_shrinkBatch is { } shrinkBatch)
            shrinkBatch.Completed -= OnShrinkCompleted;

        _shrinkBatch = null;
        _anchorsDuringShrink = null;
#if DEBUG
        _animationNotBefore = 0;
        overlay.Opacity = _originalOverlayOpacity;
#endif
        repeater.Opacity = _originalOpacity;
        transitionProvider.EndViewportLayoutChange();
        _previousIndices = null;
        _previousCards = [];
        _lastFrame = null;
    }

    private void OnRendering(object? sender, object args)
    {
        if (!repeater.IsLoaded || repeater.ItemsSourceView is not { } source)
        {
            Cancel("repeater unavailable");
            return;
        }

#if DEBUG
        if (_animationNotBefore != 0)
        {
            long now = Environment.TickCount64;
            if (now < _animationNotBefore)
            {
                TraceLayout("Before animation (paused)", source, GetVisibleCards(source, GetViewport(), out _),
                    suppressDuplicates: true);
                return;
            }

            _animationNotBefore = 0;
            _layoutDeadline = now + LayoutTimeoutMs;
        }
#endif

        if (Environment.TickCount64 >= _layoutDeadline)
        {
            TraceLayoutTimeout(source);
            Cancel("layout timeout");
            return;
        }

        var viewport = GetViewport();
        if (source.Count == 0)
        {
            AdvanceViewportTransition([], viewport);
            return;
        }

        double offset = scrollView.VerticalOffset;
        double scrollLimit = scrollView.ScrollableHeight;
        var cards = GetVisibleCards(source, viewport, out bool mismatchedSlots);
        bool waitingForArrivals = _anchorsDuringShrink is not null;
        TraceLayout(waitingForArrivals ? "Waiting for arrivals" : "Waiting for shrink-out",
            source, cards, suppressDuplicates: true);
        if (offset > scrollLimit + PositionTolerance || cards.Length == 0 ||
            (waitingForArrivals && mismatchedSlots))
        {
            _lastFrame = null;
            return;
        }

        // The scroll view can publish its new extent before arranging the clamped viewport.
        var lastFrame = _lastFrame;
        _lastFrame = new ViewportFrame(offset, scrollLimit, viewport, cards);
        if (lastFrame is null || lastFrame.Offset != offset || lastFrame.ScrollLimit != scrollLimit ||
            !lastFrame.Viewport.Equals(viewport) || !lastFrame.Cards.SequenceEqual(cards))
        {
            return;
        }

        AdvanceViewportTransition(cards, viewport);
    }

    private void AdvanceViewportTransition(VisibleCard[] cards, Rect viewport)
    {
        if (_anchorsDuringShrink is not null)
        {
            AnimateArrivals(cards, viewport);
            return;
        }

        var anchors = cards
            .Where(entry => Array.Exists(_previousCards, previous =>
                ReferenceEquals(previous.Mod, entry.Mod) && IsSamePosition(previous.Bounds, entry.Bounds)))
            .Select(entry => entry.Mod)
            .ToHashSet();
        _anchorsDuringShrink = anchors;

        var departures = overlay.Children.OfType<ModCard>()
            .Where(copy => copy.DataContext is not ModCardViewModel mod || !anchors.Contains(mod))
            .ToArray();
        if (departures.Length == 0)
        {
            AnimateArrivals(cards, viewport);
            return;
        }

        // Only switch from the debug preview when shrink-out can start.
#if DEBUG
        overlay.Opacity = _originalOverlayOpacity;
        repeater.Opacity = 0;
#endif
        // Only the overlay is visible until shrink-out completes.
        CompositionTarget.Rendering -= OnRendering;
        var compositor = ElementCompositionPreview.GetElementVisual(overlay).Compositor;
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        _shrinkBatch = batch;
        batch.Completed += OnShrinkCompleted;
        foreach (var copy in departures)
            ModCardTransitionProvider.ShrinkViewportCopy(copy);

        Debug.WriteLine($"[BrowseNarrowing] Shrink-out started. Departing={departures.Length}, anchors={anchors.Count}.");
        batch.End();
    }

    private void OnShrinkCompleted(object sender, CompositionBatchCompletedEventArgs args)
    {
        if (_shrinkBatch is not { } batch || !ReferenceEquals(sender, batch))
            return;

        batch.Completed -= OnShrinkCompleted;
        _shrinkBatch = null;
        foreach (var copy in overlay.Children.OfType<ModCard>().ToArray())
        {
            if (copy.DataContext is not ModCardViewModel mod || !_anchorsDuringShrink!.Contains(mod))
                overlay.Children.Remove(copy);
        }

        _lastFrame = null;
        _layoutDeadline = Environment.TickCount64 + LayoutTimeoutMs;
        CompositionTarget.Rendering += OnRendering;
    }

    private void AnimateArrivals(VisibleCard[] cards, Rect viewport)
    {
        var anchoredMods = new HashSet<ModCardViewModel>();
        var arrivals = new List<(ModCard Card, bool FromAbove, Rect Slot)>();
        foreach (var entry in cards)
        {
            var previous = Array.Find(_previousCards, card => ReferenceEquals(card.Mod, entry.Mod));
            bool fromAbove;
            if (previous is not null)
            {
                double verticalDelta = previous.Bounds.Y - entry.Bounds.Y;
                bool sameRow = Math.Abs(verticalDelta) <= PositionTolerance;
                if (_anchorsDuringShrink!.Contains(entry.Mod) && IsSamePosition(previous.Bounds, entry.Bounds))
                {
                    anchoredMods.Add(entry.Mod);
                    continue;
                }

                fromAbove = sameRow
                    ? previous.Bounds.Top + previous.Bounds.Height / 2 <= viewport.Height / 2
                    : verticalDelta < 0;
            }
            else
            {
                fromAbove = !_previousIndices!.TryGetValue(entry.Mod, out int oldIndex) ||
                    oldIndex < _previousCards[0].Index;
            }

            arrivals.Add((entry.Card, fromAbove, entry.Bounds));
        }

        Debug.WriteLine($"[BrowseNarrowing] Slide-in started. Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, arriving={arrivals.Count}, anchored={anchoredMods.Count}.");

        // Put every current arrival outside the viewport before revealing the live grid.
        transitionProvider.AnimateViewportArrivals(repeater, arrivals, viewport);
        TraceAnimationStart(cards, arrivals, anchoredMods);
        overlay.Children.Clear();
        RestoreRepeater();
    }

    private static bool IsSamePosition(Rect first, Rect second) =>
        Math.Abs(first.X - second.X) <= PositionTolerance &&
        Math.Abs(first.Y - second.Y) <= PositionTolerance;

    [Conditional("DEBUG")]
    private void TraceLayoutTimeout(ItemsSourceView source)
    {
        var viewport = GetViewport();
        var cards = GetVisibleCards(source, viewport, out _);
        var previous = _lastFrame;
        double offset = scrollView.VerticalOffset;
        double limit = scrollView.ScrollableHeight;
        Debug.WriteLine($"[BrowseNarrowing] Timeout after {LayoutTimeoutMs} ms. " +
            $"Offset={offset:F3}/{limit:F3}, items={source.Count}, visible={cards.Length}, " +
            $"previous offset={previous?.Offset:F3}/{previous?.ScrollLimit:F3}, previous visible={previous?.Cards.Length}, " +
            $"matching viewport={previous?.Viewport.Equals(viewport)}, matching cards={previous?.Cards.SequenceEqual(cards)}.");
        TraceLayout("Timed-out viewport", source, cards);
    }

    [Conditional("DEBUG")]
    private void TraceCapture(ItemsSourceView source, VisibleCard[] cards)
    {
        _capturedRealizedIndices = ModCardTransitionProvider.GetRealizedCards(repeater)
            .Where(card => card.DataContext is ModCardViewModel)
            .Select(card => GetBoundIndex(source, (ModCardViewModel)card.DataContext, repeater.GetElementIndex(card)))
            .Where(index => index >= 0)
            .ToHashSet();
        _lastLayoutTrace = null;
        TraceLayout("Before filter", source, cards);
    }

    [Conditional("DEBUG")]
    private void TraceLayout(string phase, ItemsSourceView source, VisibleCard[] cards, bool suppressDuplicates = false)
    {
        var viewport = GetViewport();
        var transform = repeater.TransformToVisual(overlay);
        var realized = ModCardTransitionProvider.GetRealizedCards(repeater)
            .Select(card =>
            {
                int index = repeater.GetElementIndex(card);
                int boundIndex = card.DataContext is ModCardViewModel mod ? GetBoundIndex(source, mod, index) : -1;
                return (Index: index, BoundIndex: boundIndex, Bounds: transform.TransformBounds(LayoutInformation.GetLayoutSlot(card)));
            })
            .OrderBy(entry => entry.Index)
            .ToArray();
        var visibleSlots = realized.Where(entry => ModCardTransitionProvider.Overlaps(viewport, entry.Bounds));
        var mismatched = realized.Where(entry => entry.Index != entry.BoundIndex);

        string snapshot = $"offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, " +
            $"items={source.Count}, viewport={viewport}, effective viewport={transitionProvider.Viewport}, " +
            $"realized=[{string.Join(", ", realized.Select(entry => entry.Index))}], " +
            $"in-view slots=[{string.Join(", ", visibleSlots.Select(entry => FormatSlot(entry.Index, entry.Bounds)))}], " +
            $"usable=[{string.Join(", ", cards.Select(entry => entry.Index))}], " +
            $"mismatched (repeater -> source)=[{string.Join(", ", mismatched.Select(entry => $"{entry.Index}->{entry.BoundIndex}"))}]";
        if (suppressDuplicates && snapshot == _lastLayoutTrace)
            return;

        _lastLayoutTrace = snapshot;
        Debug.WriteLine($"[BrowseNarrowing] {phase}. {snapshot}.");
    }

    [Conditional("DEBUG")]
    private void TraceAnimationStart(
        VisibleCard[] cards, List<(ModCard Card, bool FromAbove, Rect Slot)> arrivals,
        HashSet<ModCardViewModel> anchoredMods)
    {
        var plannedArrivals = arrivals.Select(entry =>
        {
            var mod = (ModCardViewModel)entry.Card.DataContext;
            int index = cards.First(card => ReferenceEquals(card.Card, entry.Card)).Index;
            string origin = _previousIndices!.TryGetValue(mod, out int oldIndex)
                ? $"old={oldIndex}, previously realized={_capturedRealizedIndices.Contains(oldIndex)}"
                : "new match";
            return $"{FormatSlot(index, entry.Slot)} ({(entry.FromAbove ? "top" : "bottom")}, {origin})";
        });
        Debug.WriteLine($"[BrowseNarrowing] Handoff. Arrivals=[{string.Join("; ", plannedArrivals)}], " +
            $"anchors=[{string.Join(", ", cards.Where(entry => anchoredMods.Contains(entry.Mod)).Select(entry => entry.Index))}].");

        _animationTraceCards = cards.ToDictionary(entry => entry.Card, entry => entry.Card.RecycleGeneration);
        _animationTraceStart = Environment.TickCount64;
        _lastUnscheduledCards = null;
        CompositionTarget.Rendering += OnAnimationTraceRendering;
    }

    private void OnAnimationTraceRendering(object? sender, object args)
    {
        if (_animationTraceCards is not { } planned || !transitionProvider.IsAnimatingViewportChange ||
            !repeater.IsLoaded || repeater.ItemsSourceView is not { } source)
        {
            StopAnimationTrace();
            return;
        }

        var unscheduled = GetVisibleCards(source, GetViewport(), out _)
            .Where(entry => !planned.TryGetValue(entry.Card, out int generation) || generation != entry.Card.RecycleGeneration)
            .Select(entry => FormatSlot(entry.Index, entry.Bounds));
        string slots = string.Join(", ", unscheduled);
        if (slots.Length > 0 && slots != _lastUnscheduledCards)
        {
            Debug.WriteLine($"[BrowseNarrowing] Unscheduled visible cards {Environment.TickCount64 - _animationTraceStart} ms into animation. " +
                $"Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, slots=[{slots}].");
        }
        _lastUnscheduledCards = slots;
    }

    [Conditional("DEBUG")]
    private void StopAnimationTrace()
    {
        if (_animationTraceCards is null)
            return;

        CompositionTarget.Rendering -= OnAnimationTraceRendering;
        _animationTraceCards = null;
    }

    private static string FormatSlot(int index, Rect slot) =>
        $"{index}@({slot.X:F1},{slot.Y:F1},{slot.Width:F1},{slot.Height:F1})";

    private Rect GetViewport() => new(0, 0, overlay.ActualWidth, overlay.ActualHeight);

    private VisibleCard[] GetVisibleCards(ItemsSourceView source, Rect viewport, out bool mismatchedSlots)
    {
        mismatchedSlots = false;
        var transform = repeater.TransformToVisual(overlay);
        var visible = new List<VisibleCard>();
        var seenIndices = new HashSet<int>();
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            var bounds = transform.TransformBounds(LayoutInformation.GetLayoutSlot(card));
            if (!ModCardTransitionProvider.Overlaps(viewport, bounds))
                continue;

            if (card.DataContext is not ModCardViewModel mod)
            {
                mismatchedSlots = true;
                continue;
            }

            int index = GetBoundIndex(source, mod, repeater.GetElementIndex(card));
            if (index < 0 || !seenIndices.Add(index))
            {
                mismatchedSlots = true;
                continue;
            }

            visible.Add(new VisibleCard(card, mod, index, bounds));
        }

        return visible.OrderBy(entry => entry.Index).ToArray();
    }

    private static int GetBoundIndex(ItemsSourceView source, ModCardViewModel mod, int reportedIndex)
    {
        if ((uint)reportedIndex < (uint)source.Count && ReferenceEquals(source.GetAt(reportedIndex), mod))
            return reportedIndex;

        // After a reflow several laid-out cards can report the same repeater index.
        int boundIndex = source.IndexOf(mod);
        return boundIndex >= 0 && ReferenceEquals(source.GetAt(boundIndex), mod) ? boundIndex : -1;
    }

    private sealed record VisibleCard(ModCard Card, ModCardViewModel Mod, int Index, Rect Bounds);
    private sealed record ViewportFrame(double Offset, double ScrollLimit, Rect Viewport, VisibleCard[] Cards);
}
