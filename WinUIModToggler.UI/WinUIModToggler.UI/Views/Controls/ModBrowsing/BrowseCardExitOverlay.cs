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

internal sealed class BrowseCardExitOverlay(ItemsRepeater repeater, Canvas canvas)
{
    private readonly Dictionary<ModCardViewModel, VisibleCard> _visibleCards = [];
    private int _captureVersion;
    private bool _awaitingRender;

    public void CaptureVisibleCards()
    {
        if (_awaitingRender || canvas.ActualWidth <= 0 || canvas.ActualHeight <= 0)
            return;

        _captureVersion++;
        _visibleCards.Clear();
        var transform = repeater.TransformToVisual(canvas);
        var viewport = GetCanvasBounds();
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            if (card.DataContext is not ModCardViewModel mod)
                continue;

            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width <= 0 || slot.Height <= 0)
                continue;

            var bounds = transform.TransformBounds(slot);
            if (ModCardTransitionProvider.Overlaps(viewport, bounds))
                _visibleCards.TryAdd(mod, new VisibleCard(slot, bounds, card.CurrentPreviewIndex));
        }

        if (_visibleCards.Count > 0)
        {
            _awaitingRender = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    public Dictionary<ModCardViewModel, Exit> CreateExits(Rect viewport, double rowSpacing)
    {
        Dictionary<ModCardViewModel, Exit> exits = [];
        if (_visibleCards.Count == 0 || repeater.ItemsSourceView is not { } source)
            return exits;

        var slots = new Dictionary<int, Rect>();
        int firstVisible = int.MaxValue;
        int lastVisible = -1;
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(repeater))
        {
            int index = repeater.GetElementIndex(card);
            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width <= 0 || slot.Height <= 0)
                continue;

            slots[index] = slot;
            if (ModCardTransitionProvider.Overlaps(viewport, slot))
            {
                firstVisible = Math.Min(firstVisible, index);
                lastVisible = Math.Max(lastVisible, index);
            }
        }

        var exitsByEdge = _visibleCards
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

        _visibleCards.Clear();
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
        _captureVersion++;
        _awaitingRender = false;
        CompositionTarget.Rendering -= OnRendering;
        _visibleCards.Clear();
        ClearVisuals();
    }

    private Rect GetCanvasBounds() => new(0, 0, canvas.ActualWidth, canvas.ActualHeight);

    private void OnRendering(object? sender, object args)
    {
        CompositionTarget.Rendering -= OnRendering;
        _awaitingRender = false;
        int version = _captureVersion;

        // Let the repeater consume the snapshot in its own rendering callback first.
        if (!repeater.DispatcherQueue.TryEnqueue(() =>
        {
            if (_captureVersion == version)
                _visibleCards.Clear();
        }))
        {
            _visibleCards.Clear();
        }
    }

    internal sealed record Exit(ModCard Card, Rect OldSlot, Vector2 Offset);
    private sealed record VisibleCard(Rect Slot, Rect Bounds, int PreviewIndex);
}
