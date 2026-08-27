using System;

namespace WinUIModToggler.UI.Models.Scrolling;

public sealed class CustomScrollEngine
{
    private const double DefaultWheelScrollAmount = 75.0;

    public static ScrollAnimationProfile GetAnimationProfile(ScrollSource source) =>
        source switch
        {
            ScrollSource.Wheel => new(DurationMs: 300, Easing: ScrollEasing.CubicEaseOut),
            ScrollSource.Keyboard => new(DurationMs: 400, Easing: ScrollEasing.CubicEaseOut),
            ScrollSource.Section => new(DurationMs: 800, Easing: ScrollEasing.CubicEaseOut),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };

    public static ScrollAnimationState CreateInitialState(double currentOffset)
    {
        return new ScrollAnimationState(
            StartOffset: currentOffset,
            TargetOffset: currentOffset,
            StartTime: DateTime.UtcNow,
            IsAnimating: false,
            Profile: null,
            Source: null);
    }

    public static double GetAnimatedOffset(ScrollAnimationState state, DateTime now)
    {
        if (!state.IsAnimating || !state.Profile.HasValue)
            return state.TargetOffset;

        var profile = state.Profile.Value;
        var elapsed = (now - state.StartTime).TotalMilliseconds;
        var progress = Math.Clamp(elapsed / profile.DurationMs, 0.0, 1.0);

        var eased = profile.Easing.CalculateEasedProgress(progress);

        return state.StartOffset + (state.TargetOffset - state.StartOffset) * eased;
    }

    public static ScrollAnimationState ProcessInput(
        ScrollAnimationState state,
        ScrollInput input,
        double currentActualOffset,
        double scrollableHeight,
        Func<ScrollDirection, double, double> keyboardTargetCalculator)
    {
        var now = DateTime.UtcNow;
        state = NormalizeScrollState(state, now, currentActualOffset);

        if (input.IsRenderTick)
            return state;

        var currentOffset = GetAnimatedOffset(state, now);

        if (input.Source == ScrollSource.Wheel)
        {
            var profile = GetAnimationProfile(ScrollSource.Wheel);
            var baseTarget = (state.IsAnimating && state.Source == ScrollSource.Wheel)
                ? state.TargetOffset
                : currentOffset;

            var nextTarget = Math.Clamp(
                baseTarget - (input.WheelDelta / 120.0 * DefaultWheelScrollAmount),
                0,
                scrollableHeight);

            return new ScrollAnimationState(
                StartOffset: currentOffset,
                TargetOffset: nextTarget,
                StartTime: now,
                IsAnimating: true,
                Profile: profile,
                Source: ScrollSource.Wheel);
        }

        if (input.Source == ScrollSource.Keyboard && input.Direction is ScrollDirection direction)
        {
            var navigationOffset = (state.IsAnimating && state.Source == ScrollSource.Keyboard)
                ? state.TargetOffset
                : currentOffset;

            var nextTarget = keyboardTargetCalculator(direction, navigationOffset);

            // If repeated input resolves to the current animation target,
            // keep the existing animation running instead of restarting it.
            if (nextTarget == state.TargetOffset)
            {
                return state;
            }

            var profile = GetAnimationProfile(ScrollSource.Keyboard);

            return new ScrollAnimationState(
                StartOffset: currentOffset,
                TargetOffset: nextTarget,
                StartTime: now,
                IsAnimating: true,
                Profile: profile,
                Source: ScrollSource.Keyboard);
        }

        if (input.Source == ScrollSource.Section && input.TargetOffset is double targetOffset)
        {
            var profile = GetAnimationProfile(ScrollSource.Section);

            return new ScrollAnimationState(
                StartOffset: currentOffset,
                TargetOffset: targetOffset,
                StartTime: now,
                IsAnimating: true,
                Profile: profile,
                Source: ScrollSource.Section);
        }

        return state;
    }

    private static ScrollAnimationState NormalizeScrollState(
        ScrollAnimationState state,
        DateTime now,
        double currentActualOffset)
    {
        if (!state.IsAnimating)
        {
            if (currentActualOffset == state.TargetOffset)
                return state;

            return new ScrollAnimationState(
                StartOffset: currentActualOffset,
                TargetOffset: currentActualOffset,
                StartTime: now,
                IsAnimating: false,
                Profile: null,
                Source: null);
        }

        if (!state.Profile.HasValue)
            return state;

        var profile = state.Profile.Value;
        if ((now - state.StartTime).TotalMilliseconds < profile.DurationMs)
            return state;

        if (currentActualOffset != state.TargetOffset)
            return state;

        return new ScrollAnimationState(
            StartOffset: currentActualOffset,
            TargetOffset: currentActualOffset,
            StartTime: now,
            IsAnimating: false,
            Profile: null,
            Source: null);
    }
}