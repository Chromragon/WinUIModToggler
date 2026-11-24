using Microsoft.UI.Dispatching;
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

internal sealed class ModCardExitOverlay(ItemsRepeater repeater, Canvas canvas)
{
    private static readonly TimeSpan CaptureTimeout = TimeSpan.FromMilliseconds(250);
    private readonly Dictionary<ModCardViewModel, VisibleCard> _visibleCards = [];
    private Rect _viewportBeforeChange;
    private DispatcherQueueTimer? _captureTimer;
    private bool _awaitingRender;

    internal double? ScrollOffsetBeforeChange { get; private set; }

    public void CaptureVisibleCards(double? scrollOffsetBeforeChange = null)
    {
        if (_awaitingRender || canvas.ActualWidth <= 0 || canvas.ActualHeight <= 0 ||
            repeater.ItemsSourceView is not { } source)
            return;

        ClearCapture();
        ScrollOffsetBeforeChange = scrollOffsetBeforeChange;
        var transform = repeater.TransformToVisual(canvas);
        var viewport = GetCanvasBounds();
        _viewportBeforeChange = canvas.TransformToVisual(repeater).TransformBounds(viewport);
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            if (card.DataContext is not ModCardViewModel mod ||
                ModCardTransitionProvider.GetBoundIndex(source, mod, repeater.GetElementIndex(card)) < 0)
                continue;

            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width <= 0 || slot.Height <= 0)
                continue;

            var bounds = transform.TransformBounds(slot);
            if (ModCardTransitionProvider.Overlaps(viewport, bounds))
                _visibleCards.TryAdd(mod, new VisibleCard(slot, bounds, card.CurrentPreviewIndex));
        }

        if (_visibleCards.Count > 0 || ScrollOffsetBeforeChange.HasValue)
        {
            _awaitingRender = true;
            CompositionTarget.Rendering += OnRendering;

            var timer = repeater.DispatcherQueue.CreateTimer();
            timer.Interval = CaptureTimeout;
            timer.IsRepeating = false;
            timer.Tick += OnCaptureTimeout;
            _captureTimer = timer;
            timer.Start();
        }
    }

    internal (Rect Viewport, Rect PreviousViewport, Dictionary<ModCardViewModel, Rect> PreviousSlots) GetLayoutCoordinates()
    {
        var transform = canvas.TransformToVisual(repeater);
        return (transform.TransformBounds(GetCanvasBounds()), _viewportBeforeChange,
            _visibleCards.ToDictionary(entry => entry.Key, entry => transform.TransformBounds(entry.Value.Bounds)));
    }

    internal HashSet<ModCardViewModel> FindStationaryMods()
    {
        HashSet<ModCardViewModel> stationaryMods = [];
        if (_visibleCards.Count == 0 || repeater.ItemsSourceView is not { } source)
            return stationaryMods;

        const double positionTolerance = 0.5;
        var transform = repeater.TransformToVisual(canvas);
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            if (card.DataContext is not ModCardViewModel mod || !_visibleCards.TryGetValue(mod, out var oldCard) ||
                ModCardTransitionProvider.GetBoundIndex(source, mod, repeater.GetElementIndex(card)) < 0)
                continue;

            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width <= 0 || slot.Height <= 0)
                continue;

            var bounds = transform.TransformBounds(slot);
            if (Math.Abs(bounds.X - oldCard.Bounds.X) <= positionTolerance &&
                Math.Abs(bounds.Y - oldCard.Bounds.Y) <= positionTolerance)
            {
                stationaryMods.Add(mod);
            }
        }

        return stationaryMods;
    }

    public Dictionary<ModCardViewModel, Exit> CreateExits(
        Rect viewport, double rowSpacing, IReadOnlySet<ModCardViewModel> stationaryMods)
    {
        Dictionary<ModCardViewModel, Exit> exits = [];
        if (_visibleCards.Count == 0 || repeater.ItemsSourceView is not { } source)
            return exits;

        var slots = new Dictionary<int, Rect>();
        int firstVisible = int.MaxValue;
        int lastVisible = -1;
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            if (card.DataContext is not ModCardViewModel mod)
                continue;

            int index = ModCardTransitionProvider.GetBoundIndex(source, mod, repeater.GetElementIndex(card));
            var slot = LayoutInformation.GetLayoutSlot(card);
            if (index < 0 || slot.Width <= 0 || slot.Height <= 0)
                continue;

            slots[index] = slot;
            if (ModCardTransitionProvider.Overlaps(viewport, slot))
            {
                firstVisible = Math.Min(firstVisible, index);
                lastVisible = Math.Max(lastVisible, index);
            }
        }

        var exitsByEdge = _visibleCards
            .Where(entry => !stationaryMods.Contains(entry.Key))
            .Select(entry => (Mod: entry.Key, Card: entry.Value, Index: source.IndexOf(entry.Key)))
            .Where(entry => entry.Index >= 0)
            .Select(entry => (entry.Mod, entry.Card, ExitsBelow: GetExitEdge(entry.Index)))
            .Where(entry => entry.ExitsBelow.HasValue)
            .GroupBy(entry => entry.ExitsBelow.GetValueOrDefault());

        var canvasVisual = ElementCompositionPreview.GetElementVisual(canvas);
        canvasVisual.Clip ??= canvasVisual.Compositor.CreateInsetClip();
        foreach (var group in exitsByEdge)
        {
            double travel = ModCardTransitionProvider.GetViewportExitTravel(
                group.Select(entry => entry.Card.Bounds), GetCanvasBounds(), rowSpacing, group.Key);
            if (travel == 0)
                continue;

            foreach (var (mod, oldCard, _) in group)
            {
                var card = ModCard.CreateExitCopy(mod, oldCard.PreviewIndex);
                var bounds = oldCard.Bounds;
                card.Width = bounds.Width;
                card.Height = bounds.Height;
                Canvas.SetLeft(card, bounds.X);
                Canvas.SetTop(card, bounds.Y);
                canvas.Children.Add(card);
                // The repeater starts transitions during rendering, after the regular layout pass.
                card.Measure(new Size(bounds.Width, bounds.Height));
                card.Arrange(bounds);
                exits.Add(mod, new Exit(card, oldCard.Slot, new Vector2(0, (float)travel)));
            }
        }

        ClearCapture();
        return exits;

        bool? GetExitEdge(int index)
        {
            if (slots.TryGetValue(index, out var slot))
            {
                if (slot.Top >= viewport.Bottom)
                    return true;
                if (slot.Bottom <= viewport.Top)
                    return false;

                return null;
            }

            if (lastVisible >= 0)
            {
                if (index > lastVisible)
                    return true;
                if (index < firstVisible)
                    return false;
            }

            return null;
        }
    }

    public void ClearVisuals() => canvas.Children.Clear();

    public void Reset()
    {
        ClearCapture();
        ClearVisuals();
    }

    private void ClearCapture()
    {
        if (_awaitingRender)
        {
            CompositionTarget.Rendering -= OnRendering;
            _awaitingRender = false;
        }

        if (_captureTimer is { } timer)
        {
            timer.Stop();
            timer.Tick -= OnCaptureTimeout;
            _captureTimer = null;
        }

        _visibleCards.Clear();
        _viewportBeforeChange = default;
        ScrollOffsetBeforeChange = null;
    }

    private Rect GetCanvasBounds() => new(0, 0, canvas.ActualWidth, canvas.ActualHeight);

    private void OnRendering(object? sender, object args)
    {
        CompositionTarget.Rendering -= OnRendering;
        // A subsequent update can capture its own scene. This snapshot stays
        // available for the current batch until consumed or timed out.
        _awaitingRender = false;
    }

    private void OnCaptureTimeout(DispatcherQueueTimer sender, object args)
    {
        if (ReferenceEquals(_captureTimer, sender))
            ClearCapture();
    }

    internal sealed record Exit(ModCard Card, Rect OldSlot, Vector2 Offset);
    private sealed record VisibleCard(Rect Slot, Rect Bounds, int PreviewIndex);
}
