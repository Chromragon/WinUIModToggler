using System;
using System.Runtime.CompilerServices;
using WinUIModToggler.AppRuntime.Models;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.UI.Services;

public sealed class ModCardAnimationSyncService
{
    public Compositor Compositor { get; }
    private readonly ConditionalWeakTable<CardSystemElement, CompositionPropertySet> _loops = new();

    public ModCardAnimationSyncService()
    {
        // Ensured to run on UI thread during app startup or container resolution
        Compositor = CompositionTarget.GetCompositorForCurrentThread()
            ?? throw new InvalidOperationException("Compositor must be initialized on the UI thread.");

    }

    public CompositionPropertySet GetLoop(CardSystemElement border)
    {
        var loop = _loops.GetValue(border, _ => Compositor.CreatePropertySet());
        double duration = Math.Clamp(border.ActiveBorder?.DurationMilliseconds ?? 1500, 100, 60000);
        if (loop.TryGetScalar("Duration", out float previous) == CompositionGetValueStatus.Succeeded &&
            previous == (float)duration)
            return loop;

        loop.InsertScalar("Duration", (float)duration);
        loop.InsertScalar("Progress", 0.0f);
        var animation = Compositor.CreateScalarKeyFrameAnimation();
        var sineEaseInOut = Compositor.CreateCubicBezierEasingFunction(
            new System.Numerics.Vector2(0.42f, 0.0f),
            new System.Numerics.Vector2(0.58f, 1.0f)
        );

        animation.InsertKeyFrame(0.0f, 0.0f);
        animation.InsertKeyFrame(0.5f, 1.0f, sineEaseInOut);
        animation.InsertKeyFrame(1.0f, 0.0f, sineEaseInOut);

        animation.Duration = TimeSpan.FromMilliseconds(duration);
        animation.IterationBehavior = AnimationIterationBehavior.Forever;

        loop.StartAnimation("Progress", animation);
        return loop;
    }
}