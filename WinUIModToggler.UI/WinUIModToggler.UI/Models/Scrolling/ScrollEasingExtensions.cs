using System;

namespace WinUIModToggler.UI.Models.Scrolling;

public static class ScrollEasingExtensions
{
    public static double CalculateEasedProgress(this ScrollEasing easing, double progress) => easing switch
    {
        ScrollEasing.Linear => progress,
        ScrollEasing.QuadraticEaseOut => 1.0 - Math.Pow(1.0 - progress, 2),
        ScrollEasing.CubicEaseOut => 1.0 - Math.Pow(1.0 - progress, 3),
        ScrollEasing.QuarticEaseOut => 1.0 - Math.Pow(1.0 - progress, 4),
        ScrollEasing.QuinticEaseOut => 1.0 - Math.Pow(1.0 - progress, 5),
        ScrollEasing.SineEaseOut => Math.Sin(progress * Math.PI / 2.0),
        ScrollEasing.ExponentialEaseOut => progress >= 1.0 ? 1.0 : 1.0 - Math.Pow(2.0, -10.0 * progress),
        ScrollEasing.CircularEaseOut => Math.Sqrt(1.0 - Math.Pow(progress - 1.0, 2)),
        ScrollEasing.SmoothStep => progress * progress * (3.0 - 2.0 * progress),
        ScrollEasing.SmootherStep => progress * progress * progress * (progress * (progress * 6.0 - 15.0) + 10.0),
        ScrollEasing.CubicEaseInOut => progress < 0.5 ? 4.0 * progress * progress * progress : 1.0 - Math.Pow(-2.0 * progress + 2.0, 3) / 2.0,
        ScrollEasing.SineEaseInOut => -(Math.Cos(Math.PI * progress) - 1.0) / 2.0,
        _ => progress
    };
}