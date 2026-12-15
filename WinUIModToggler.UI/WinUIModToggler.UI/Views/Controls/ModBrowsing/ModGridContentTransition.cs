using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using Windows.Foundation;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridContentTransition(
    ScrollView scrollView,
    ModCardExitOverlay cardExits,
    ModCardTransitionProvider cardTransitions,
    Func<bool> hasVisibleContent,
    Action? prepareSwap = null)
{
    // Match the forward EntranceNavigationTransitionInfo used by the tab frame.
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan EntranceDuration = TimeSpan.FromMilliseconds(300);
    internal const double EntranceSlideDistance = 140;

    private FrameworkElement? _surface;
    private Storyboard? _storyboard;
    private Action? _applyProfileIfCanceled;
    private int _transitionVersion;

    public bool IsProfileChangePending => _applyProfileIfCanceled is not null;
    public bool IsApplying { get; private set; }
    public bool IsReplacing { get; private set; }

    public void Start(Action apply) => Start(apply, afterProfileUpdates: null);

    public void StartProfileChange(Action apply, Action afterProfileUpdates) =>
        Start(apply, afterProfileUpdates);

    private void Start(Action apply, Action? afterProfileUpdates)
    {
        Cancel();
        if (afterProfileUpdates is not null)
            _applyProfileIfCanceled = apply;

        var surface = scrollView.Parent as FrameworkElement ?? scrollView;
        _surface = surface;

        if (!hasVisibleContent())
        {
            SwapContent(apply, afterProfileUpdates);
            return;
        }

        var storyboard = new Storyboard();
        storyboard.Children.Add(CreateAnimation(
            surface, nameof(UIElement.Opacity), 1, 0, FadeOutDuration,
            new KeySpline { ControlPoint1 = new Point(0.7, 0), ControlPoint2 = new Point(1, 0.5) }));
        Play(storyboard, () => SwapContent(apply, afterProfileUpdates));
    }

    private void SwapContent(Action apply, Action? afterProfileUpdates)
    {
        if (_surface is not { } surface)
            return;

        _applyProfileIfCanceled = null;
        int version = _transitionVersion;
        surface.Opacity = 0;
        StopStoryboard();

        IsApplying = true;
        try
        {
            prepareSwap?.Invoke();
            cardExits.Reset();
            // Keep collection transitions quiet while the whole grid moves.
            cardTransitions.BeginViewportLayoutChange();
            IsReplacing = true;

            apply();

            // Profile changes queue view-model updates. Wait for them before exposing the grid.
            if (afterProfileUpdates is not null && scrollView.DispatcherQueue.TryEnqueue(
                    DispatcherQueuePriority.Low, () => FinishSwap(version, afterProfileUpdates)))
                return;
        }
        catch
        {
            Cancel();
            throw;
        }

        FinishSwap(version, afterProfileUpdates);
    }

    private void FinishSwap(int version, Action? afterProfileUpdates)
    {
        if (version != _transitionVersion)
            return;

        try
        {
            afterProfileUpdates?.Invoke();
            CompositionTarget.Rendering += OnLayoutReady;
        }
        catch
        {
            Cancel();
            throw;
        }
        finally
        {
            IsApplying = false;
        }
    }

    private void OnLayoutReady(object? sender, object args)
    {
        CompositionTarget.Rendering -= OnLayoutReady;
        if (_surface is not { } surface || !hasVisibleContent())
        {
            Cancel();
            return;
        }

        var slide = new TranslateTransform { Y = EntranceSlideDistance };
        surface.RenderTransform = slide;
        surface.Opacity = 1;

        var storyboard = new Storyboard();
        storyboard.Children.Add(CreateEntranceAnimation(slide));
        Play(storyboard, Cancel);
    }

    internal static DoubleAnimationUsingKeyFrames CreateEntranceAnimation(
        TranslateTransform slide, TimeSpan? duration = null) =>
        CreateAnimation(
            slide, nameof(TranslateTransform.Y), EntranceSlideDistance, 0, duration ?? EntranceDuration,
            new KeySpline { ControlPoint1 = new Point(0.1, 0.9), ControlPoint2 = new Point(0.2, 1) });

    private void Play(Storyboard storyboard, Action completed)
    {
        _storyboard = storyboard;
        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(_storyboard, storyboard))
                completed();
        };
        storyboard.Begin();
    }

    private void StopStoryboard()
    {
        var storyboard = _storyboard;
        _storyboard = null;
        storyboard?.Stop();
    }

    public void Cancel()
    {
        if (_surface is not { } surface)
            return;

        _transitionVersion++;
        var applyProfile = _applyProfileIfCanceled;
        _applyProfileIfCanceled = null;
        IsApplying = false;
        CompositionTarget.Rendering -= OnLayoutReady;
        _surface = null;
        surface.Opacity = 1;
        StopStoryboard();
        surface.ClearValue(UIElement.RenderTransformProperty);

        if (IsReplacing)
        {
            IsReplacing = false;
            cardTransitions.EndViewportLayoutChange();
        }

        // Leaving the page during the fade still honors the profile selection.
        applyProfile?.Invoke();
    }

    private static DoubleAnimationUsingKeyFrames CreateAnimation(
        DependencyObject target, string property, double from, double to, TimeSpan duration, KeySpline easing)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame
        {
            Value = from,
            KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero)
        });
        animation.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            Value = to,
            KeyTime = KeyTime.FromTimeSpan(duration),
            KeySpline = easing
        });

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        return animation;
    }
}
