using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Windows.Foundation;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed partial class ModCardTransitionProvider(
    bool animateResetRemovals = false,
    ModCardExitOverlay? exitOverlay = null,
    ScrollView? scrollView = null,
    bool raiseArrivalsFromAbove = false)
    : ItemCollectionTransitionProvider
{
    // Each phase waits for the preceding phase when both are present.
    private static readonly TimeSpan ShrinkOutDuration = TimeSpan.FromSeconds(0.17);
    private static readonly TimeSpan RepositionDuration = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan ViewportEntranceDuration = TimeSpan.FromMilliseconds(260);
    private const double ViewportEntranceGap = 12;
    private static readonly TimeSpan GrowInDuration = TimeSpan.FromSeconds(0.17);
    private static readonly (Vector2 First, Vector2 Second) ShrinkOutEasing = (new(1, 0), new(1, 1));
    private static readonly (Vector2 First, Vector2 Second) RepositionEasing = (new(0.25f, 0), new(0.35f, 1));
    private static readonly (Vector2 First, Vector2 Second) GrowInEasing = (new(0.35f, 0), new(0.65f, 1));
    private static readonly Vector2 ScaleOrigin = new(0.5f, 0.5f);

    private const string VisualTranslation = "TransformMatrix._41_42";
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(1);
    private static readonly Vector3 CollapsedScale = new(0, 0, 1);

    private AnimationBatch? _activeBatch;
    private bool _layoutChangeInProgress;

    internal Rect? Viewport { get; set; }
    internal bool IsAnimatingViewportChange => _activeBatch is { Transitions.Count: 0 };

    internal void BeginViewportLayoutChange()
    {
        _layoutChangeInProgress = true;
        if (_activeBatch is { } batch)
            FinishBatch(batch, interrupted: true);
    }

    internal void EndViewportLayoutChange() => _layoutChangeInProgress = false;

    internal static void ShrinkViewportCopy(ModCard card) =>
        StartScale(card, removing: true, delay: TimeSpan.Zero);

    internal void AnimateViewportChange(
        ItemsRepeater repeater,
        Compositor compositor,
        IReadOnlyList<(ModCard Card, bool FromAbove, Rect Slot)> arrivals,
        IReadOnlyList<(ModCard Card, Vector2 Offset)> repositions,
        IReadOnlyDictionary<ModCard, Vector2> exits,
        IReadOnlyList<ModCard> additions,
        Rect viewport)
    {
        bool hasMovement = arrivals.Count > 0 || repositions.Count > 0 || exits.Count > 0;
        if (!hasMovement && additions.Count == 0)
            return;

        var batch = new AnimationBatch(compositor.CreateScopedBatch(CompositionBatchTypes.Animation)) { Repeater = repeater };
        _activeBatch = batch;
        batch.Composition.Completed += OnBatchCompleted;
        WatchOverlaySource(batch, repeater);

        var movementDuration = arrivals.Count > 0 ? ViewportEntranceDuration : RepositionDuration;
        foreach (var (card, offset) in repositions)
            StartTranslation(batch, card, offset, TimeSpan.Zero, movementDuration);

        foreach (var (copy, offset) in exits)
            StartTranslation(batch, copy, Vector2.Zero, TimeSpan.Zero, movementDuration, finalOffset: offset);

        StartViewportEntrances(batch, arrivals, viewport, TimeSpan.Zero);

        var growInDelay = hasMovement ? movementDuration : TimeSpan.Zero;
        foreach (var card in additions)
            StartScale(batch, card, removing: false, delay: growInDelay);

        batch.Composition.End();
    }

    protected override bool ShouldAnimateCore(ItemCollectionTransition transition) =>
        !_layoutChangeInProgress && (transition.Operation switch
        {
            // WinUI also queues Add when initial layout realizes the first card for measurement.
            ItemCollectionTransitionOperation.Add =>
                (transition.Triggers & (ItemCollectionTransitionTriggers.CollectionChangeAdd |
                                        ItemCollectionTransitionTriggers.CollectionChangeReset)) != 0,
            ItemCollectionTransitionOperation.Move =>
                (transition.Triggers & (ItemCollectionTransitionTriggers.CollectionChangeAdd |
                                        ItemCollectionTransitionTriggers.CollectionChangeRemove |
                                        ItemCollectionTransitionTriggers.CollectionChangeReset)) != 0,
            _ => true
        });

    protected override void StartTransitions(IList<ItemCollectionTransition> transitions)
    {
        if (_layoutChangeInProgress)
            return;

        if (_activeBatch is { } activeBatch)
        {
            // Follow-up layout can queue more transitions for the same collection while copies slide out.
            if (!activeBatch.ItemsChanged && activeBatch.OverlaySource is { } source &&
                ReferenceEquals(activeBatch.Repeater?.ItemsSourceView, source))
            {
                return;
            }

            FinishBatch(activeBatch, interrupted: true);
            // WinUI completes the incoming transitions we leave unstarted.
            return;
        }

        // The scroll view can clamp either before or after WinUI starts the batch.
        var oldOffset = exitOverlay?.ScrollOffsetBeforeChange;
        if (scrollView is not null &&
            Math.Max(oldOffset ?? 0, scrollView.VerticalOffset) > scrollView.ScrollableHeight + 0.5)
        {
            return;
        }

        bool hasAdditions = transitions.Any(transition => transition.Operation == ItemCollectionTransitionOperation.Add);
        var pending = transitions
            .Where(transition => transition.Operation != ItemCollectionTransitionOperation.Remove ||
                                 animateResetRemovals || !hasAdditions ||
                                 !transition.Triggers.HasFlag(ItemCollectionTransitionTriggers.CollectionChangeReset))
            .ToList();
        if (pending.Count == 0)
            return;

        // Multiple arrange passes can queue several moves for the same card before rendering.
        var cards = pending
            .Select(transition => transition.Start())
            .GroupBy(progress => (ModCard)progress.Element)
            .ToList();

        var repeater = VisualTreeHelper.GetParent(cards[0].Key) as ItemsRepeater;
        var removals = cards
            .Where(card => card.Any(progress => progress.Transition.Operation == ItemCollectionTransitionOperation.Remove))
            .Select(card => card.Key)
            .ToHashSet();
        var recycledCopies = new HashSet<ModCard>();
        var repositions = new Dictionary<ModCard, Rect>();
        if (repeater is not null && removals.Count > 0)
            FindRecycledMoves(repeater, removals, recycledCopies, repositions);

        // Scroll anchoring can move a layout slot while keeping the card in place on screen.
        bool viewportMoved = oldOffset is double previousOffset && scrollView is not null &&
            Math.Abs(scrollView.VerticalOffset - previousOffset) > 0.5;
        bool useCapturedLayout = oldOffset.HasValue && (viewportMoved ||
            pending.Any(transition => transition.Triggers.HasFlag(ItemCollectionTransitionTriggers.CollectionChangeAdd)));
        var capturedLayout = useCapturedLayout ? exitOverlay?.GetLayoutCoordinates() : null;
        var animationViewport = capturedLayout?.Viewport ?? Viewport;
        var stationaryMods = useCapturedLayout ? exitOverlay?.FindStationaryMods() ?? [] : [];

        var layout = repeater?.Layout as UniformGridLayout;
        // A copy can start its own border animation. Set it up before opening the finite batch.
        var overlayExits = exitOverlay is not null && layout is not null &&
            animationViewport is { } viewport && viewport.Width > 0 && viewport.Height > 0 && double.IsFinite(viewport.Bottom)
            ? exitOverlay.CreateExits(viewport, layout.MinRowSpacing, stationaryMods)
            : [];
        bool UsesExitOverlay(ModCard card) =>
            card.DataContext is ModCardViewModel mod && overlayExits.ContainsKey(mod);

        bool IsStationary(ModCard card) =>
            card.DataContext is ModCardViewModel mod && stationaryMods.Contains(mod);

        if (capturedLayout is { } capture && repeater?.ItemsSourceView is { } currentSource)
        {
            // Recycling can report an Add or omit the Move for a retained card.
            foreach (var card in GetRealizedCards(repeater))
            {
                if (card.DataContext is ModCardViewModel mod &&
                    capture.PreviousSlots.TryGetValue(mod, out var oldSlot) &&
                    !stationaryMods.Contains(mod) && !removals.Contains(card) &&
                    Overlaps(capture.Viewport, LayoutInformation.GetLayoutSlot(card)) &&
                    GetBoundIndex(currentSource, mod, repeater.GetElementIndex(card)) >= 0)
                {
                    repositions[card] = oldSlot;
                }
            }
        }

        bool hasRemovals = removals.Any(card => !recycledCopies.Contains(card) && !UsesExitOverlay(card) && !IsStationary(card));
        var repositionDelay = hasRemovals ? ShrinkOutDuration : TimeSpan.Zero;
        var incomingCards = new HashSet<ModCard>();

        var compositor = ElementCompositionPreview.GetElementVisual(cards[0].Key).Compositor;
        var batch = new AnimationBatch(compositor.CreateScopedBatch(CompositionBatchTypes.Animation))
        {
            StationaryMods = stationaryMods
        };
        _activeBatch = batch;
        batch.Composition.Completed += OnBatchCompleted;

        foreach (var cardTransitions in cards)
        {
            var card = cardTransitions.Key;
            batch.Transitions.AddRange(cardTransitions);

            bool usesExitOverlay = UsesExitOverlay(card);
            bool isStationary = IsStationary(card);
            if (recycledCopies.Contains(card) || ((usesExitOverlay || isStationary) && removals.Contains(card)))
            {
                // The mod's motion is represented by a different visual.
                ElementCompositionPreview.GetElementVisual(card).Opacity = 0;
                continue;
            }

            if (usesExitOverlay || isStationary)
            {
                repositions.Remove(card);
                continue;
            }

            if (repositions.ContainsKey(card))
                continue;

            if (removals.Contains(card))
            {
                batch.HeldSlots.Add(LayoutInformation.GetLayoutSlot(card));
                StartScale(batch, card, removing: true, delay: TimeSpan.Zero);
            }
            else if (cardTransitions.Any(progress => progress.Transition.Operation == ItemCollectionTransitionOperation.Add))
            {
                incomingCards.Add(card);
            }
            else
            {
                repositions.Add(card, cardTransitions.First().Transition.OldBounds);
            }
        }

        if (capturedLayout is { } coordinates)
        {
            // Keep the old slots relative to the viewport the user saw before scroll anchoring.
            double shiftX = coordinates.Viewport.X - coordinates.PreviousViewport.X;
            double shiftY = coordinates.Viewport.Y - coordinates.PreviousViewport.Y;
            foreach (var (card, previousSlot) in repositions.ToArray())
            {
                // A visible exit is handled by the overlay. A live card can be recycled past this edge.
                if (!Overlaps(coordinates.Viewport, LayoutInformation.GetLayoutSlot(card)))
                    repositions.Remove(card);
                else if (card.DataContext is ModCardViewModel mod && coordinates.PreviousSlots.TryGetValue(mod, out var oldSlot))
                    repositions[card] = oldSlot;
                else
                    repositions[card] = new Rect(previousSlot.X + shiftX, previousSlot.Y + shiftY, previousSlot.Width, previousSlot.Height);
            }
        }

        batch.HeldSlots.AddRange(repositions.Values);
        batch.HeldSlots.AddRange(capturedLayout is { } capturedCoordinates
            ? overlayExits.Keys.Select(mod => capturedCoordinates.PreviousSlots[mod])
            : overlayExits.Values.Select(exit => exit.OldSlot));
        bool includeUntrackedCards = hasRemovals &&
            pending.Any(transition => transition.Operation == ItemCollectionTransitionOperation.Remove &&
                (transition.Triggers & (ItemCollectionTransitionTriggers.CollectionChangeRemove |
                                        ItemCollectionTransitionTriggers.CollectionChangeReset)) ==
                ItemCollectionTransitionTriggers.CollectionChangeRemove);
        bool hasViewportEntrances = repeater is not null &&
            StartViewportEntrances(batch, repeater, incomingCards, repositions, animationViewport, includeUntrackedCards, repositionDelay);

        // Local moves finish with the viewport entrances when both are in the batch.
        var movementDuration = hasViewportEntrances ? ViewportEntranceDuration : RepositionDuration;
        foreach (var exit in overlayExits.Values)
            StartTranslation(batch, exit.Card, Vector2.Zero, repositionDelay, movementDuration, finalOffset: exit.Offset);

        var viewportExits = GetViewportExitOffsets(repositions, layout, animationViewport);
        foreach (var (card, oldSlot) in repositions)
        {
            if (!batch.Animations.ContainsKey(card))
            {
                Vector2? exitOffset = viewportExits.TryGetValue(card, out var offset) ? offset : null;
                StartReposition(batch, card, oldSlot, repositionDelay, movementDuration, exitOffset);
            }
        }

        var revealDelay = repositionDelay +
            (repositions.Count > 0 || hasViewportEntrances || overlayExits.Count > 0 ? movementDuration : TimeSpan.Zero);
        foreach (var card in incomingCards)
            StartScale(batch, card, removing: false, delay: revealDelay);

        if (repeater is not null && batch.HeldSlots.Count > 0)
        {
            batch.Repeater = repeater;
            if (useCapturedLayout && overlayExits.Count > 0)
                WatchOverlaySource(batch, repeater);

            var revealDuration = incomingCards.Count > 0 || FindCardsInOccupiedSlots(batch, repeater).Any()
                ? GrowInDuration
                : RevealDuration;
            batch.RevealAfterReposition = CreateRevealAnimation(compositor, revealDelay, revealDuration);
        }

        batch.Composition.End();

        if (batch.Repeater is { } activeRepeater)
        {
            // Attach the opacity expression outside the finite composition batch.
            activeRepeater.LayoutUpdated += OnRepeaterLayoutUpdated;
            HoldCardsInOccupiedSlots(batch);
        }

    }

    private static void FindRecycledMoves(
        ItemsRepeater repeater,
        HashSet<ModCard> removals,
        HashSet<ModCard> recycledCopies,
        Dictionary<ModCard, Rect> recycledSlots)
    {
        var realizedByMod = GetRealizedCards(repeater)
            .Where(card => card.DataContext is ModCardViewModel)
            .ToLookup(card => (ModCardViewModel)card.DataContext);

        foreach (var oldCard in removals)
        {
            if (oldCard.DataContext is not ModCardViewModel mod)
                continue;

            var newCard = realizedByMod[mod].FirstOrDefault(card => !removals.Contains(card));
            var oldSlot = LayoutInformation.GetLayoutSlot(oldCard);
            if (newCard is not null && oldSlot.Width > 0 && oldSlot.Height > 0 &&
                recycledSlots.TryAdd(newCard, oldSlot))
            {
                recycledCopies.Add(oldCard);
            }
        }
    }

    private bool StartViewportEntrances(
        AnimationBatch batch,
        ItemsRepeater repeater,
        HashSet<ModCard> incomingCards,
        Dictionary<ModCard, Rect> repositions,
        Rect? animationViewport,
        bool includeUntrackedCards,
        TimeSpan delay)
    {
        if (animationViewport is not { } viewport || viewport.Width <= 0 || viewport.Height <= 0 ||
            !double.IsFinite(viewport.Bottom))
        {
            return false;
        }

        var candidates = repositions
            .Where(move => !Overlaps(viewport, move.Value))
            .Select(move => (Card: move.Key, FromAbove: move.Value.Bottom <= viewport.Top));
        if (includeUntrackedCards)
        {
            candidates = candidates.Concat(FindCardsInOccupiedSlots(batch, repeater)
                .Where(card => !incomingCards.Contains(card) && !repositions.ContainsKey(card))
                .Select(card => (Card: card, FromAbove: false)));
        }

        var arrivals = candidates
            .Select(candidate => (candidate.Card, candidate.FromAbove, Slot: LayoutInformation.GetLayoutSlot(candidate.Card)))
            .Where(arrival => Overlaps(viewport, arrival.Slot));
        return StartViewportEntrances(batch, arrivals, viewport, delay);
    }

    private bool StartViewportEntrances(
        AnimationBatch batch, IEnumerable<(ModCard Card, bool FromAbove, Rect Slot)> entries,
        Rect viewport, TimeSpan delay)
    {
        bool hasArrivals = false;
        foreach (var arrivals in entries.GroupBy(entry => entry.FromAbove))
        {
            hasArrivals = true;
            // Each group keeps its final columns and row spacing as it enters.
            double offsetY = arrivals.Key
                ? viewport.Top - arrivals.Max(arrival => arrival.Slot.Bottom) - ViewportEntranceGap
                : viewport.Bottom - arrivals.Min(arrival => arrival.Slot.Top) + ViewportEntranceGap;
            var offset = new Vector2(0, (float)offsetY);
            int zIndex = raiseArrivalsFromAbove && arrivals.Key ? 1 : -1;
            foreach (var (card, _, _) in arrivals)
            {
                card.SetTransitionZIndex(zIndex);
                StartTranslation(batch, card, offset, delay, ViewportEntranceDuration);
            }
        }

        return hasArrivals;
    }

    private static Dictionary<ModCard, Vector2> GetViewportExitOffsets(
        Dictionary<ModCard, Rect> repositions,
        UniformGridLayout? layout,
        Rect? animationViewport)
    {
        var offsets = new Dictionary<ModCard, Vector2>();
        if (layout is null || animationViewport is not { } viewport ||
            !double.IsFinite(viewport.Top) || !double.IsFinite(viewport.Bottom))
        {
            return offsets;
        }

        var exits = repositions
            .Where(move => Overlaps(viewport, move.Value))
            .Select(move => (Card: move.Key, OldSlot: move.Value, NewSlot: LayoutInformation.GetLayoutSlot(move.Key)))
            .Where(move => move.NewSlot.Width > 0 && move.NewSlot.Height > 0 &&
                (move.NewSlot.Top >= viewport.Bottom || move.NewSlot.Bottom <= viewport.Top))
            .GroupBy(move => move.NewSlot.Top >= viewport.Bottom);

        foreach (var group in exits)
        {
            // Move each group by whole rows so its last visible row clears the viewport.
            bool exitsBelow = group.Key;
            double travel = GetViewportExitTravel(
                group.Select(move => move.OldSlot), viewport, layout.MinRowSpacing, exitsBelow);
            if (travel == 0)
                continue;

            foreach (var (card, oldSlot, newSlot) in group)
            {
                offsets.Add(card, new Vector2(
                    (float)(oldSlot.X - newSlot.X),
                    (float)(oldSlot.Y + travel - newSlot.Y)));
            }
        }

        return offsets;
    }

    internal static double GetViewportExitTravel(
        IEnumerable<Rect> oldSlots, Rect viewport, double rowSpacing, bool exitsBelow)
    {
        double rowPitch = oldSlots.First().Height + rowSpacing;
        if (rowPitch <= 0 || !double.IsFinite(rowPitch))
            return 0;

        double distanceToEdge = exitsBelow
            ? viewport.Bottom - oldSlots.Min(slot => slot.Top)
            : oldSlots.Max(slot => slot.Bottom) - viewport.Top;
        double travel = Math.Ceiling(distanceToEdge / rowPitch) * rowPitch;
        return exitsBelow ? travel : -travel;
    }

    private void OnRepeaterLayoutUpdated(object sender, object args)
    {
        if (_activeBatch is { Repeater: not null } batch)
            HoldCardsInOccupiedSlots(batch);
    }

    private static void HoldCardsInOccupiedSlots(AnimationBatch batch)
    {
        if (batch.Repeater is not { } repeater || batch.RevealAfterReposition is not { } reveal)
            return;

        foreach (var card in FindCardsInOccupiedSlots(batch, repeater))
        {
            var visual = ElementCompositionPreview.GetElementVisual(card);
            visual.StartAnimation(nameof(Visual.Opacity), reveal);
            batch.Animations[card] = new RunningAnimation(card.RecycleGeneration, visual, nameof(Visual.Opacity));
        }
    }

    private static IEnumerable<ModCard> FindCardsInOccupiedSlots(AnimationBatch batch, ItemsRepeater repeater)
    {
        // A collection change can realize cards without queuing an Add or Move for them.
        foreach (var card in GetRealizedCards(repeater))
        {
            if (card.DataContext is ModCardViewModel mod && batch.StationaryMods.Contains(mod))
                continue;

            if (batch.Animations.TryGetValue(card, out var animation) && animation.RecycleGeneration == card.RecycleGeneration)
                continue;

            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width > 0 && slot.Height > 0 && batch.HeldSlots.Any(held => Overlaps(held, slot)))
                yield return card;
        }
    }

    internal static IEnumerable<ModCard> GetRealizedCards(ItemsRepeater repeater)
    {
        int childCount = VisualTreeHelper.GetChildrenCount(repeater);
        for (int i = 0; i < childCount; i++)
        {
            if (VisualTreeHelper.GetChild(repeater, i) is ModCard card && repeater.GetElementIndex(card) >= 0)
                yield return card;
        }
    }

    internal static int GetBoundIndex(ItemsSourceView source, ModCardViewModel mod, int reportedIndex)
    {
        if ((uint)reportedIndex < (uint)source.Count && ReferenceEquals(source.GetAt(reportedIndex), mod))
            return reportedIndex;

        // After a reflow several laid-out cards can report the same repeater index.
        int boundIndex = source.IndexOf(mod);
        return boundIndex >= 0 && ReferenceEquals(source.GetAt(boundIndex), mod) ? boundIndex : -1;
    }

    internal static bool Overlaps(Rect first, Rect second) =>
        first.Width > 0 && first.Height > 0 &&
        first.Left < second.Right && first.Right > second.Left &&
        first.Top < second.Bottom && first.Bottom > second.Top;

    private static void StartScale(AnimationBatch batch, ModCard card, bool removing, TimeSpan delay)
    {
        var visual = StartScale(card, removing, delay);
        batch.Animations[card] = new RunningAnimation(card.RecycleGeneration, visual, nameof(Visual.Scale));
    }

    private static Visual StartScale(ModCard card, bool removing, TimeSpan delay)
    {
        var visual = ElementCompositionPreview.GetElementVisual(card);
        visual.CenterPoint = new Vector3(card.ActualSize * ScaleOrigin, 0);
        var compositor = visual.Compositor;
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.Duration = removing ? ShrinkOutDuration : GrowInDuration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        if (delay > TimeSpan.Zero)
        {
            animation.DelayTime = delay;
            animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }

        var (firstControlPoint, secondControlPoint) = removing ? ShrinkOutEasing : GrowInEasing;
        var easing = compositor.CreateCubicBezierEasingFunction(firstControlPoint, secondControlPoint);
        animation.InsertKeyFrame(0f, removing ? Vector3.One : CollapsedScale);
        animation.InsertKeyFrame(1f, removing ? CollapsedScale : Vector3.One, easing);
        visual.StartAnimation(nameof(Visual.Scale), animation);
        return visual;
    }

    private static void StartReposition(
        AnimationBatch batch, ModCard card, Rect oldSlot, TimeSpan delay, TimeSpan duration, Vector2? exitOffset)
    {
        // The layout is already final. Animate the temporary offset back to zero.
        var newSlot = LayoutInformation.GetLayoutSlot(card);
        var offset = new Vector2((float)(oldSlot.X - newSlot.X), (float)(oldSlot.Y - newSlot.Y));
        StartTranslation(batch, card, offset, delay, duration, exitOffset);
    }

    private static void StartTranslation(
        AnimationBatch batch, ModCard card, Vector2 offset, TimeSpan delay, TimeSpan duration,
        Vector2? exitOffset = null, Vector2 finalOffset = default)
    {
        var visual = ElementCompositionPreview.GetElementVisual(card);
        var compositor = visual.Compositor;
        var animation = compositor.CreateVector2KeyFrameAnimation();
        animation.DelayTime = delay;
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        animation.Duration = duration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        var (firstControlPoint, secondControlPoint) = RepositionEasing;
        var easing = compositor.CreateCubicBezierEasingFunction(firstControlPoint, secondControlPoint);
        animation.InsertKeyFrame(0f, offset);
        if (exitOffset is { } hiddenOffset)
        {
            // The last keyframe restores the true position while both slots are off-screen.
            animation.InsertKeyFrame(0.99f, hiddenOffset, easing);
            animation.InsertKeyFrame(1f, Vector2.Zero);
        }
        else
        {
            animation.InsertKeyFrame(1f, finalOffset, easing);
        }

        visual.StartAnimation(VisualTranslation, animation);
        batch.Animations[card] = new RunningAnimation(card.RecycleGeneration, visual, VisualTranslation);
    }

    private static ExpressionAnimation CreateRevealAnimation(Compositor compositor, TimeSpan delay, TimeSpan duration)
    {
        var phase = compositor.CreatePropertySet();
        phase.InsertScalar("Opacity", 0f);
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.DelayTime = delay;
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        animation.Duration = duration;
        var (firstControlPoint, secondControlPoint) = GrowInEasing;
        var easing = compositor.CreateCubicBezierEasingFunction(firstControlPoint, secondControlPoint);
        animation.InsertKeyFrame(0f, 0f);
        animation.InsertKeyFrame(1f, 1f, easing);
        phase.StartAnimation("Opacity", animation);

        var reveal = compositor.CreateExpressionAnimation("phase.Opacity");
        reveal.SetReferenceParameter("phase", phase);
        return reveal;
    }

    private void WatchOverlaySource(AnimationBatch batch, ItemsRepeater repeater)
    {
        if (repeater.ItemsSourceView is { } source)
        {
            batch.OverlaySource = source;
            source.CollectionChanged += OnOverlaySourceChanged;
        }
    }

    private void OnOverlaySourceChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_activeBatch is { OverlaySource: not null } batch)
            batch.ItemsChanged = true;
    }

    private void OnBatchCompleted(object sender, CompositionBatchCompletedEventArgs args)
    {
        if (_activeBatch is { } batch && ReferenceEquals(batch.Composition, sender))
            FinishBatch(batch, interrupted: false);
    }

    private void FinishBatch(AnimationBatch batch, bool interrupted)
    {
        if (interrupted && batch.Transitions.Count == 0)
            Debug.WriteLine($"[ModGridNarrowing] Animation interrupted. Collection changed={batch.ItemsChanged}.");

        _activeBatch = null;
        batch.Composition.Completed -= OnBatchCompleted;

        if (batch.OverlaySource is { } source)
            source.CollectionChanged -= OnOverlaySourceChanged;

        if (batch.Repeater is { } repeater)
            repeater.LayoutUpdated -= OnRepeaterLayoutUpdated;

        foreach (var (card, animation) in batch.Animations)
        {
            // A recycled card can already be animating in another repeater.
            if (card.RecycleGeneration != animation.RecycleGeneration)
                continue;

            if (animation.Property == nameof(Visual.Opacity))
            {
                animation.Visual.StopAnimation(animation.Property);
                animation.Visual.Opacity = 1;
            }
            else if (interrupted)
            {
                animation.Visual.StopAnimation(animation.Property);
            }

            card.RestoreTransitionZIndex();
        }

        exitOverlay?.ClearVisuals();

        foreach (var transition in batch.Transitions)
            transition.Complete();

    }

    private sealed class AnimationBatch(CompositionScopedBatch composition)
    {
        public CompositionScopedBatch Composition { get; } = composition;
        public HashSet<ModCardViewModel> StationaryMods { get; init; } = [];
        public ItemsSourceView? OverlaySource { get; set; }
        public bool ItemsChanged { get; set; }
        public Dictionary<ModCard, RunningAnimation> Animations { get; } = [];
        public List<ItemCollectionTransitionProgress> Transitions { get; } = [];
        public List<Rect> HeldSlots { get; } = [];
        public ExpressionAnimation? RevealAfterReposition { get; set; }
        public ItemsRepeater? Repeater { get; set; }
    }

    private sealed record RunningAnimation(int RecycleGeneration, Visual Visual, string Property);
}
