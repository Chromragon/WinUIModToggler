using System;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.UI.Services;

public sealed class ModCardAnimationSyncService
{
    public Compositor Compositor { get; }
    public CompositionPropertySet SharedPropertySet { get; }

    public ModCardAnimationSyncService()
    {
        // Ensured to run on UI thread during app startup or container resolution
        Compositor = CompositionTarget.GetCompositorForCurrentThread()
            ?? throw new InvalidOperationException("Compositor must be initialized on the UI thread.");

        SharedPropertySet = Compositor.CreatePropertySet();
        SharedPropertySet.InsertScalar("Progress", 0.0f);

        StartGlobalLoop();
    }

    private void StartGlobalLoop()
    {
        var animation = Compositor.CreateScalarKeyFrameAnimation();
        var sineEaseInOut = Compositor.CreateCubicBezierEasingFunction(
            new System.Numerics.Vector2(0.42f, 0.0f),
            new System.Numerics.Vector2(0.58f, 1.0f)
        );

        animation.InsertKeyFrame(0.0f, 0.0f);
        animation.InsertKeyFrame(0.5f, 1.0f, sineEaseInOut);
        animation.InsertKeyFrame(1.0f, 0.0f, sineEaseInOut);

        animation.Duration = TimeSpan.FromSeconds(1.5);
        animation.IterationBehavior = AnimationIterationBehavior.Forever;

        SharedPropertySet.StartAnimation("Progress", animation);
    }
}