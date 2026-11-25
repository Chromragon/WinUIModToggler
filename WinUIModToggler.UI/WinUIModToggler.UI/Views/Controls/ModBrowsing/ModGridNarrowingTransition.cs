using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Windows.Foundation;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridNarrowingTransition(
    ItemsRepeater repeater, ScrollView scrollView, Canvas overlay,
    ModCardExitOverlay cardExits, ModCardTransitionProvider transitionProvider, string traceTag,
    bool animateRetainedCardsSeparately = false)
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
    private HashSet<ModCardViewModel>? _heldModsDuringShrink;

    private HashSet<int> _capturedRealizedIndices = [];
    private string? _lastLayoutTrace;
    private Dictionary<ModCard, int>? _animationTraceCards;
    private long _animationTraceStart;
    private string? _lastUnscheduledCards;

    public bool TryBegin()
    {
        StopAnimationTrace();
        if (_heldModsDuringShrink is not null)
            Cancel("superseded during the viewport transition");

        if (_previousIndices is not null)
        {
            Debug.WriteLine($"[{traceTag}] Applying another narrowing while waiting for layout.");
            // Consecutive narrowings can still use the viewport the user last saw.
            StartLayoutWait();
            return true;
        }

        if (!repeater.IsLoaded || repeater.ItemsSourceView is not { } source ||
            GetViewport() is not { Width: > 0, Height: > 0 } viewport)
        {
            Debug.WriteLine($"[{traceTag}] Skipped capture because the viewport or item source was unavailable.");
            return false;
        }

        var visibleCards = GetVisibleCards(source, viewport, out _);
        TraceCapture(source, visibleCards);
        if (visibleCards.Length == 0)
        {
            Debug.WriteLine($"[{traceTag}] Skipped capture with no visible cards. Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, items={source.Count}.");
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
            Debug.WriteLine($"[{traceTag}] Showing the live grid for {AnimationDelayMs} ms before animation.");
        }
#endif
        _layoutDeadline = now + LayoutTimeoutMs;
    }

    public void Cancel(string reason)
    {
        StopAnimationTrace();
        if (_previousIndices is null)
            return;

        Debug.WriteLine($"[{traceTag}] Canceled viewport transition ({reason}). Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}.");
        overlay.Children.Clear();
        RestoreRepeater();
    }

    private void RestoreRepeater()
    {
        CompositionTarget.Rendering -= OnRendering;
        if (_shrinkBatch is { } shrinkBatch)
            shrinkBatch.Completed -= OnShrinkCompleted;

        _shrinkBatch = null;
        _heldModsDuringShrink = null;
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
            AdvanceViewportTransition(source, [], viewport);
            return;
        }

        double offset = scrollView.VerticalOffset;
        double scrollLimit = scrollView.ScrollableHeight;
        var cards = GetVisibleCards(source, viewport, out bool mismatchedSlots);
        bool waitingForArrivals = _heldModsDuringShrink is not null;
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

        AdvanceViewportTransition(source, cards, viewport);
    }

    private void AdvanceViewportTransition(ItemsSourceView source, VisibleCard[] cards, Rect viewport)
    {
        if (_heldModsDuringShrink is not null)
        {
            AnimateViewportChange(source, cards, viewport);
            return;
        }

        var heldCards = animateRetainedCardsSeparately
            ? _previousCards.Where(entry => source.IndexOf(entry.Mod) >= 0)
            : cards.Where(entry => Array.Exists(_previousCards, previous =>
                ReferenceEquals(previous.Mod, entry.Mod) && IsSamePosition(previous.Bounds, entry.Bounds)));
        var heldMods = heldCards.Select(entry => entry.Mod).ToHashSet();
        _heldModsDuringShrink = heldMods;

        var departures = overlay.Children.OfType<ModCard>()
            .Where(copy => copy.DataContext is not ModCardViewModel mod || !heldMods.Contains(mod))
            .ToArray();
        if (departures.Length == 0)
        {
            AnimateViewportChange(source, cards, viewport);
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

        Debug.WriteLine($"[{traceTag}] Shrink-out started. Departing={departures.Length}, held={heldMods.Count}.");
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
            if (copy.DataContext is not ModCardViewModel mod || !_heldModsDuringShrink!.Contains(mod))
                overlay.Children.Remove(copy);
        }

        _lastFrame = null;
        _layoutDeadline = Environment.TickCount64 + LayoutTimeoutMs;
        CompositionTarget.Rendering += OnRendering;
    }

    private void AnimateViewportChange(ItemsSourceView source, VisibleCard[] cards, Rect viewport)
    {
        var anchoredMods = new HashSet<ModCardViewModel>();
        var arrivals = new List<(ModCard Card, bool FromAbove, Rect Slot)>();
        var repositions = new List<(ModCard Card, Vector2 Offset)>();
        var additions = new List<ModCard>();
        foreach (var entry in cards)
        {
            var previous = Array.Find(_previousCards, card => ReferenceEquals(card.Mod, entry.Mod));
            bool fromAbove;
            if (previous is not null)
            {
                double verticalDelta = previous.Bounds.Y - entry.Bounds.Y;
                bool sameRow = Math.Abs(verticalDelta) <= PositionTolerance;
                if (_heldModsDuringShrink!.Contains(entry.Mod))
                {
                    if (IsSamePosition(previous.Bounds, entry.Bounds))
                    {
                        anchoredMods.Add(entry.Mod);
                        continue;
                    }

                    if (animateRetainedCardsSeparately)
                    {
                        repositions.Add((entry.Card,
                            new Vector2((float)(previous.Bounds.X - entry.Bounds.X), (float)verticalDelta)));
                        continue;
                    }
                }

                fromAbove = sameRow
                    ? previous.Bounds.Top + previous.Bounds.Height / 2 <= viewport.Height / 2
                    : verticalDelta < 0;
            }
            else
            {
                bool wasInSource = _previousIndices!.TryGetValue(entry.Mod, out int oldIndex);
                if (!wasInSource && animateRetainedCardsSeparately)
                {
                    additions.Add(entry.Card);
                    continue;
                }

                fromAbove = !wasInSource || oldIndex < _previousCards[0].Index;
            }

            arrivals.Add((entry.Card, fromAbove, entry.Bounds));
        }

        var exits = animateRetainedCardsSeparately ? GetRetainedExits(source, cards, viewport) : [];
        foreach (var copy in overlay.Children.OfType<ModCard>().ToArray())
        {
            if (!exits.ContainsKey(copy))
                overlay.Children.Remove(copy);
        }

        Debug.WriteLine($"[{traceTag}] Movement started. Offset={scrollView.VerticalOffset:F3}/{scrollView.ScrollableHeight:F3}, " +
            $"arriving={arrivals.Count}, repositioning={repositions.Count}, exiting={exits.Count}, " +
            $"growing={additions.Count}, anchored={anchoredMods.Count}.");

        // Apply the starting offsets and scales before revealing the live grid.
        // ScrollView animates the repeater itself, so use the sibling overlay to get the compositor.
        var compositor = ElementCompositionPreview.GetElementVisual(overlay).Compositor;
        transitionProvider.AnimateViewportChange(repeater, compositor, arrivals, repositions, exits, additions, viewport);
        TraceAnimationStart(cards, arrivals, anchoredMods);
        RestoreRepeater();
    }

    private Dictionary<ModCard, Vector2> GetRetainedExits(ItemsSourceView source, VisibleCard[] cards, Rect viewport)
    {
        var exits = new Dictionary<ModCard, Vector2>();
        if (cards.Length == 0 || repeater.Layout is not UniformGridLayout layout)
            return exits;

        int firstVisible = cards[0].Index;
        int lastVisible = cards[^1].Index;
        var groups = overlay.Children.OfType<ModCard>()
            .Select(copy => (Card: copy, Index: source.IndexOf(copy.DataContext),
                Previous: Array.Find(_previousCards, entry => ReferenceEquals(entry.Mod, copy.DataContext))))
            .Where(exit => exit.Previous is not null && exit.Index >= 0 &&
                (exit.Index < firstVisible || exit.Index > lastVisible))
            .GroupBy(exit => exit.Index > lastVisible);

        foreach (var group in groups)
        {
            double travel = ModCardTransitionProvider.GetViewportExitTravel(
                group.Select(exit => exit.Previous!.Bounds), viewport, layout.MinRowSpacing, group.Key);
            if (travel != 0)
            {
                foreach (var exit in group)
                    exits.Add(exit.Card, new Vector2(0, (float)travel));
            }
        }

        return exits;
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
        Debug.WriteLine($"[{traceTag}] Timeout after {LayoutTimeoutMs} ms. " +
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
            .Select(card => ModCardTransitionProvider.GetBoundIndex(source, (ModCardViewModel)card.DataContext, repeater.GetElementIndex(card)))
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
                int boundIndex = card.DataContext is ModCardViewModel mod ? ModCardTransitionProvider.GetBoundIndex(source, mod, index) : -1;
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
        Debug.WriteLine($"[{traceTag}] {phase}. {snapshot}.");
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
        Debug.WriteLine($"[{traceTag}] Handoff. Arrivals=[{string.Join("; ", plannedArrivals)}], " +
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
            Debug.WriteLine($"[{traceTag}] Unscheduled visible cards {Environment.TickCount64 - _animationTraceStart} ms into animation. " +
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

            int index = ModCardTransitionProvider.GetBoundIndex(source, mod, repeater.GetElementIndex(card));
            if (index < 0 || !seenIndices.Add(index))
            {
                mismatchedSlots = true;
                continue;
            }

            visible.Add(new VisibleCard(card, mod, index, bounds));
        }

        return visible.OrderBy(entry => entry.Index).ToArray();
    }

    private sealed record VisibleCard(ModCard Card, ModCardViewModel Mod, int Index, Rect Bounds);
    private sealed record ViewportFrame(double Offset, double ScrollLimit, Rect Viewport, VisibleCard[] Cards);
}
