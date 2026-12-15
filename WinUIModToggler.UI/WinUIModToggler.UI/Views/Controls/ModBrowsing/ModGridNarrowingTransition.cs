using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Windows.Foundation;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridNarrowingTransition(
    ItemsRepeater repeater, ScrollView scrollView, Canvas overlay,
    ModCardExitOverlay cardExits, ModCardTransitionProvider transitionProvider,
    bool animateRetainedCardsSeparately = false)
{
    private const double PositionTolerance = 0.5;
    private const long LayoutTimeoutMs = 250;

    private Dictionary<ModCardViewModel, int>? _previousIndices;
    private VisibleCard[] _previousCards = [];
    private ViewportFrame? _lastFrame;
    private long _layoutDeadline;
    private double _originalOpacity;
    private CompositionScopedBatch? _shrinkBatch;
    private HashSet<ModCardViewModel>? _heldModsDuringShrink;

    internal bool IsRunning => _previousIndices is not null;

    public bool TryBegin()
    {
        if (_heldModsDuringShrink is not null)
            Cancel();

        if (_previousIndices is not null)
        {
            // Consecutive narrowings can still use the viewport the user last saw.
            StartLayoutWait();
            return true;
        }

        if (!repeater.IsLoaded || repeater.ItemsSourceView is not { } source ||
            GetViewport() is not { Width: > 0, Height: > 0 } viewport)
        {
            return false;
        }

        var visibleCards = GetVisibleCards(source, viewport, out _);
        if (visibleCards.Length == 0)
        {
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
        StartLayoutWait();
        CompositionTarget.Rendering += OnRendering;
        return true;
    }

    private void StartLayoutWait()
    {
        _lastFrame = null;
        long now = Environment.TickCount64;
        repeater.Opacity = 0;
        _layoutDeadline = now + LayoutTimeoutMs;
    }

    public void Cancel()
    {
        if (_previousIndices is null)
            return;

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
            Cancel();
            return;
        }

        if (Environment.TickCount64 >= _layoutDeadline)
        {
            Cancel();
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

        // Only the overlay is visible until shrink-out completes.
        CompositionTarget.Rendering -= OnRendering;
        var compositor = ElementCompositionPreview.GetElementVisual(overlay).Compositor;
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        _shrinkBatch = batch;
        batch.Completed += OnShrinkCompleted;
        foreach (var copy in departures)
            ModCardTransitionProvider.ShrinkViewportCopy(copy);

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
                        continue;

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

        // Apply the starting offsets and scales before revealing the live grid.
        // ScrollView animates the repeater itself, so use the sibling overlay to get the compositor.
        var compositor = ElementCompositionPreview.GetElementVisual(overlay).Compositor;
        transitionProvider.AnimateViewportChange(repeater, compositor, arrivals, repositions, exits, additions, viewport);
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
