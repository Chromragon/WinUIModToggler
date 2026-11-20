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

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed partial class ModCardTransitionProvider(bool animateResetRemovals = false)
    : ItemCollectionTransitionProvider
{
    // The grid snaps and grow-in starts when shrink-out ends.
    private static readonly TimeSpan ShrinkOutDuration = TimeSpan.FromSeconds(0.17);
    private static readonly TimeSpan GrowInDuration = TimeSpan.FromSeconds(0.17);
    private static readonly (Vector2 First, Vector2 Second) ShrinkOutEasing = (new(1, 0), new(1, 1));
    private static readonly (Vector2 First, Vector2 Second) GrowInEasing = (new(0.35f, 0), new(0.65f, 1));
    private static readonly Vector2 ScaleOrigin = new(0.5f, 0.5f);

    private const string VisualTranslation = "TransformMatrix._41_42";
    private static readonly TimeSpan InstantSnapDuration = TimeSpan.FromMilliseconds(1);
    private static readonly Vector3 CollapsedScale = new(0, 0, 1);

    private AnimationBatch? _activeBatch;

    protected override bool ShouldAnimateCore(ItemCollectionTransition transition) =>
        transition.Operation switch
        {
            // WinUI also queues Add when initial layout realizes the first card for measurement.
            ItemCollectionTransitionOperation.Add =>
                (transition.Triggers & (ItemCollectionTransitionTriggers.CollectionChangeAdd |
                                        ItemCollectionTransitionTriggers.CollectionChangeReset)) != 0,
            ItemCollectionTransitionOperation.Move =>
                (transition.Triggers & (ItemCollectionTransitionTriggers.CollectionChangeRemove |
                                        ItemCollectionTransitionTriggers.CollectionChangeReset)) != 0,
            _ => true
        };

    protected override void StartTransitions(IList<ItemCollectionTransition> transitions)
    {
        if (_activeBatch is { } activeBatch)
        {
            FinishBatch(activeBatch, interrupted: true);
            // WinUI completes the incoming transitions we leave unstarted.
            return;
        }

        bool hasAdditions = transitions.Any(transition => transition.Operation == ItemCollectionTransitionOperation.Add);
        var pending = transitions
            .Where(transition => transition.Operation != ItemCollectionTransitionOperation.Remove ||
                                 animateResetRemovals || !hasAdditions ||
                                 !transition.Triggers.HasFlag(ItemCollectionTransitionTriggers.CollectionChangeReset))
            .ToList();
        bool hasRemovals = pending.Any(transition => transition.Operation == ItemCollectionTransitionOperation.Remove);
        if (!hasRemovals && !hasAdditions)
            return;

        // Multiple arrange passes can queue several moves for the same card before rendering.
        var cards = pending
            .Where(transition => hasRemovals || transition.Operation != ItemCollectionTransitionOperation.Move)
            .Select(transition => transition.Start())
            .GroupBy(progress => (ModCard)progress.Element)
            .ToList();

        var compositor = ElementCompositionPreview.GetElementVisual(cards[0].Key).Compositor;
        var batch = new AnimationBatch(compositor.CreateScopedBatch(CompositionBatchTypes.Animation));
        _activeBatch = batch;
        batch.Composition.Completed += OnBatchCompleted;
        Visual? exitVisual = null;

        foreach (var cardTransitions in cards)
        {
            var card = cardTransitions.Key;
            var visual = ElementCompositionPreview.GetElementVisual(card);
            bool removing = cardTransitions.Any(progress => progress.Transition.Operation == ItemCollectionTransitionOperation.Remove);
            bool adding = cardTransitions.Any(progress => progress.Transition.Operation == ItemCollectionTransitionOperation.Add);
            string property;

            if (removing || adding)
            {
                visual.CenterPoint = new Vector3(card.ActualSize * ScaleOrigin, 0);
                StartScale(visual, removing, !removing && hasRemovals);
                if (removing)
                {
                    exitVisual ??= visual;
                    batch.HeldSlots.Add(LayoutInformation.GetLayoutSlot(card));
                }

                property = nameof(Visual.Scale);
            }
            else
            {
                var oldBounds = cardTransitions.First().Transition.OldBounds;
                var newBounds = LayoutInformation.GetLayoutSlot(card);
                batch.HeldSlots.Add(oldBounds);
                var offset = new Vector2((float)(oldBounds.X - newBounds.X), (float)(oldBounds.Y - newBounds.Y));
                HoldUntilSnap(visual, offset);
                property = VisualTranslation;
            }

            batch.Animations[card] = new RunningAnimation(card.RecycleGeneration, visual, property);
            batch.Transitions.AddRange(cardTransitions);
        }

        batch.Composition.End();

        if (exitVisual is not null && VisualTreeHelper.GetParent(cards[0].Key) is ItemsRepeater repeater)
        {
            // Keep this expression outside the finite batch so it cannot hold completion open.
            batch.RevealAfterExit = compositor.CreateExpressionAnimation("exitCard.Scale.X > 0.0 ? 0.0 : 1.0");
            batch.RevealAfterExit.SetReferenceParameter("exitCard", exitVisual);
            batch.Repeater = repeater;
            repeater.LayoutUpdated += OnRepeaterLayoutUpdated;
            HoldCardsInOccupiedSlots(batch);
        }
    }

    private void OnRepeaterLayoutUpdated(object sender, object args)
    {
        if (_activeBatch is { Repeater: not null } batch)
            HoldCardsInOccupiedSlots(batch);
    }

    private static void HoldCardsInOccupiedSlots(AnimationBatch batch)
    {
        if (batch.Repeater is not { } repeater || batch.RevealAfterExit is not { } reveal)
            return;

        // Virtualization can realize a card during a removal without queuing an Add or Move.
        int childCount = VisualTreeHelper.GetChildrenCount(repeater);
        for (int i = 0; i < childCount; i++)
        {
            if (VisualTreeHelper.GetChild(repeater, i) is not ModCard card || repeater.GetElementIndex(card) < 0)
                continue;
            if (batch.Animations.TryGetValue(card, out var animation) && animation.RecycleGeneration == card.RecycleGeneration)
                continue;

            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Width <= 0 || slot.Height <= 0 || !batch.HeldSlots.Any(held => Overlaps(held, slot)))
                continue;

            var visual = ElementCompositionPreview.GetElementVisual(card);
            visual.StartAnimation(nameof(Visual.Opacity), reveal);
            batch.Animations[card] = new RunningAnimation(card.RecycleGeneration, visual, nameof(Visual.Opacity));
        }
    }

    private static bool Overlaps(Rect first, Rect second) =>
        first.Width > 0 && first.Height > 0 &&
        first.Left < second.Right && first.Right > second.Left &&
        first.Top < second.Bottom && first.Bottom > second.Top;

    private static void StartScale(Visual visual, bool removing, bool waitForRemovals)
    {
        var compositor = visual.Compositor;
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.Duration = removing ? ShrinkOutDuration : GrowInDuration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        if (waitForRemovals)
        {
            animation.DelayTime = ShrinkOutDuration;
            animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        }

        var (firstControlPoint, secondControlPoint) = removing ? ShrinkOutEasing : GrowInEasing;
        var easing = compositor.CreateCubicBezierEasingFunction(firstControlPoint, secondControlPoint);
        animation.InsertKeyFrame(0f, removing ? Vector3.One : CollapsedScale);
        animation.InsertKeyFrame(1f, removing ? CollapsedScale : Vector3.One, easing);
        visual.StartAnimation(nameof(Visual.Scale), animation);
    }

    private static void HoldUntilSnap(Visual visual, Vector2 offset)
    {
        // Layout has already moved the card. Hold it at its old position until exits finish.
        var animation = visual.Compositor.CreateVector2KeyFrameAnimation();
        animation.DelayTime = ShrinkOutDuration;
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        animation.Duration = InstantSnapDuration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        animation.InsertKeyFrame(0f, offset);
        animation.InsertKeyFrame(1f, Vector2.Zero);
        visual.StartAnimation(VisualTranslation, animation);
    }

    private void OnBatchCompleted(object sender, CompositionBatchCompletedEventArgs args)
    {
        if (_activeBatch is { } batch && ReferenceEquals(batch.Composition, sender))
            FinishBatch(batch, interrupted: false);
    }

    private void FinishBatch(AnimationBatch batch, bool interrupted)
    {
        _activeBatch = null;
        batch.Composition.Completed -= OnBatchCompleted;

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
        }

        foreach (var transition in batch.Transitions)
            transition.Complete();
    }

    private sealed class AnimationBatch(CompositionScopedBatch composition)
    {
        public CompositionScopedBatch Composition { get; } = composition;
        public Dictionary<ModCard, RunningAnimation> Animations { get; } = [];
        public List<ItemCollectionTransitionProgress> Transitions { get; } = [];
        public List<Rect> HeldSlots { get; } = [];
        public ExpressionAnimation? RevealAfterExit { get; set; }
        public ItemsRepeater? Repeater { get; set; }
    }

    private sealed record RunningAnimation(int RecycleGeneration, Visual Visual, string Property);
}
