using System;

namespace WinUIModToggler.UI.Models.Scrolling;

public enum ScrollDirection
{
    Up,
    Down
}

public enum ScrollEasing
{
    Linear,
    QuadraticEaseOut,
    CubicEaseOut,
    QuarticEaseOut,
    QuinticEaseOut,
    SineEaseOut,
    ExponentialEaseOut,
    CircularEaseOut,
    SmoothStep,
    SmootherStep,
    CubicEaseInOut,
    SineEaseInOut
}

public enum ScrollSource
{
    Wheel,
    Keyboard,
    Section
}

public readonly record struct ScrollAnimationProfile(
    double DurationMs,
    ScrollEasing Easing);

public readonly record struct ScrollInput(
    ScrollSource? Source,
    ScrollDirection? Direction = null,
    double WheelDelta = 0,
    double? TargetOffset = null,
    bool IsRenderTick = false);

public readonly record struct ScrollAnimationState(
    double StartOffset,
    double TargetOffset,
    DateTime StartTime,
    DateTime LastInputTime, // Tracks the physical tick timestamp separately from animation start
    bool IsAnimating,
    ScrollAnimationProfile? Profile,
    ScrollSource? Source);