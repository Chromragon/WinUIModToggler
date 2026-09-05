using System;

namespace WinUIModToggler.UI.Models.Scrolling;

public sealed class CustomScrollEngine
{
    private const double DefaultWheelScrollAmount = 85.0;

    public static ScrollAnimationProfile GetAnimationProfile(ScrollSource source) =>
        source switch
        {
            ScrollSource.Wheel => new(DurationMs: 300, Easing: ScrollEasing.Linear),
            ScrollSource.Keyboard => new(DurationMs: 400, Easing: ScrollEasing.CubicEaseOut),
            ScrollSource.Section => new(DurationMs: 800, Easing: ScrollEasing.CubicEaseOut),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };

    public static ScrollAnimationState CreateInitialState(double currentOffset)
    {
        var now = DateTime.UtcNow;

        return new ScrollAnimationState(
            StartOffset: currentOffset,
            TargetOffset: currentOffset,
            StartTime: now,
            LastInputTime: now,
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
            double startOffset = currentOffset;

            bool isContinuingWheelScroll =
                state.IsAnimating &&
                state.Source == ScrollSource.Wheel;

            // 1. Measure tick gap from the physical last input time (pass LastInputTime in state)
            double timeSinceLastTickMs = isContinuingWheelScroll
                ? (now - state.LastInputTime).TotalMilliseconds
                : 1000.0;

            // Detect direction shift
            double wheelDeltaDirection = -Math.Sign(input.WheelDelta);
            double activeTravelDirection = Math.Sign(state.TargetOffset - state.StartOffset);
            bool isSameDirection = activeTravelDirection == 0 || wheelDeltaDirection == activeTravelDirection;

            double baseTarget = (isContinuingWheelScroll && isSameDirection)
                ? state.TargetOffset
                : currentOffset;

            // 2. Tighter Acceleration Trigger (requires rapid consecutive physical ticks < 110ms)
            double accelerationMultiplier = 1.0;
            if (isContinuingWheelScroll && isSameDirection && timeSinceLastTickMs < 110.0)
            {
                double speedRatio = Math.Clamp(1.0 - (timeSinceLastTickMs / 110.0), 0.0, 1.0);
                accelerationMultiplier = 1.0 + (0.25 * Math.Pow(speedRatio, 1.2)); // Softer 1.0x -> 1.25x ramp
            }

            double wheelDistance =
                (input.WheelDelta / 120.0) * DefaultWheelScrollAmount;

            double nextTarget = Math.Clamp(
                baseTarget - (wheelDistance * accelerationMultiplier),
                0,
                scrollableHeight);

            if (nextTarget == state.TargetOffset)
            {
                return state;
            }

            double totalDistance = Math.Abs(nextTarget - startOffset);

            // 3. Relaxed Initial Duration Ramp (180ms baseline instead of 140ms)
            // 100px notch -> ~180ms (smooth, natural starting glide)
            // 300px sweep -> ~250ms
            // 500px+ fast flick -> ~290ms
            int durationMs = totalDistance switch
            {
                <= 110.0 => 180,
                <= 350.0 => (int)(180 + ((totalDistance - 110.0) * 0.3)), // Linear ramp: 180ms -> 252ms
                _ => 290
            };

            // 4. Uniform CubicEaseOut for softer deceleration
            ScrollEasing easing = ScrollEasing.CubicEaseOut;

            return new ScrollAnimationState(
                StartOffset: startOffset,
                TargetOffset: nextTarget,
                StartTime: now,
                LastInputTime: now, // Track input tick timestamp separately from animation StartTime
                IsAnimating: true,
                Profile: new ScrollAnimationProfile(durationMs, easing),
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
                LastInputTime: now,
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
                LastInputTime: now,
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
        // Case 1: Idle state - maintain sync with physical UI offset if dragged externally
        if (!state.IsAnimating)
        {
            if (currentActualOffset == state.TargetOffset && currentActualOffset == state.StartOffset)
                return state;

            return new ScrollAnimationState(
                StartOffset: currentActualOffset,
                TargetOffset: currentActualOffset,
                StartTime: now,
                LastInputTime: state.LastInputTime, // Preserve physical input timestamp
                IsAnimating: false,
                Profile: null,
                Source: null);
        }

        if (!state.Profile.HasValue)
            return state;

        // Case 2: Active animation in progress - let it run
        var profile = state.Profile.Value;
        if ((now - state.StartTime).TotalMilliseconds < profile.DurationMs)
            return state;

        // Case 3: Duration elapsed - force completion regardless of minor layout thread sub-pixel lag
        return new ScrollAnimationState(
            StartOffset: currentActualOffset,
            TargetOffset: currentActualOffset,
            StartTime: now,
            LastInputTime: state.LastInputTime, // Preserve physical input timestamp
            IsAnimating: false,
            Profile: null,
            Source: null);
    }
}