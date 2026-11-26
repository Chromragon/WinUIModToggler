using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using VirtualKey = Windows.System.VirtualKey;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridScrollNavigation
{
    private static readonly TimeSpan JumpDelay = TimeSpan.FromMilliseconds(150);
    private const double LeadInViewports = 4;
    private const double ApproachViewports = 4;

    private readonly ScrollView _scrollView;
    private readonly Action _prepareKeyboardNavigation;
    private readonly DispatcherQueueTimer _jumpTimer;
    private double _jumpOffset;
    private double _destinationOffset;

    public ModGridScrollNavigation(ScrollView scrollView, Action prepareKeyboardNavigation)
    {
        _scrollView = scrollView;
        _prepareKeyboardNavigation = prepareKeyboardNavigation;
        _jumpTimer = scrollView.DispatcherQueue.CreateTimer();
        _jumpTimer.Interval = JumpDelay;
        _jumpTimer.IsRepeating = false;
        _jumpTimer.Tick += CompleteJump;

        // Intercept Home and End before ScrollView handles the bubbling KeyDown event.
        scrollView.PreviewKeyDown += OnPreviewKeyDown;
        scrollView.AddHandler(UIElement.PointerWheelChangedEvent,
            new PointerEventHandler((_, _) => Cancel()), handledEventsToo: true);
        scrollView.StateChanged += (_, _) =>
        {
            if (scrollView.State is ScrollingInteractionState.Interaction or ScrollingInteractionState.Inertia)
                Cancel();
        };
        scrollView.Unloaded += (_, _) => Cancel();
    }

    public void NavigateTo(double destinationOffset)
    {
        Cancel();

        double currentOffset = _scrollView.VerticalOffset;
        double viewportHeight = _scrollView.ActualHeight;
        double scrollableHeight = _scrollView.ScrollableHeight;
        double destination = Math.Clamp(destinationOffset, 0, scrollableHeight);
        double distance = destination - currentOffset;

        if (viewportHeight <= 0 || Math.Abs(distance) <= viewportHeight * (LeadInViewports + ApproachViewports))
        {
            ScrollTo(destination, ScrollingAnimationMode.Enabled);
            return;
        }

        double direction = Math.Sign(distance);
        double leadInOffset = currentOffset + direction * viewportHeight * LeadInViewports;
        _jumpOffset = destination - direction * viewportHeight * ApproachViewports;
        _destinationOffset = destination;

        // Animate the departure and arrival, skipping the middle of a long virtualized scroll.
        ScrollTo(leadInOffset, ScrollingAnimationMode.Enabled);
        _jumpTimer.Start();
    }

    public void Cancel() => _jumpTimer.Stop();

    public void ScrollTo(double offset, ScrollingAnimationMode animationMode)
    {
        _scrollView.ScrollTo(
            0,
            Math.Clamp(offset, 0, _scrollView.ScrollableHeight),
            new ScrollingScrollOptions(animationMode, ScrollingSnapPointsMode.Ignore));
    }

    private void CompleteJump(DispatcherQueueTimer sender, object args)
    {
        if (!_scrollView.IsLoaded)
            return;

        ScrollTo(_jumpOffset, ScrollingAnimationMode.Disabled);
        ScrollTo(_destinationOffset, ScrollingAnimationMode.Enabled);
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (FocusManager.GetFocusedElement(_scrollView.XamlRoot) is TextBox or AutoSuggestBox)
            return;

        if (e.Key is VirtualKey.Home or VirtualKey.End)
        {
            e.Handled = true;
            if (e.KeyStatus.WasKeyDown)
                return;

            _prepareKeyboardNavigation();
            NavigateTo(e.Key == VirtualKey.Home ? 0 : _scrollView.ScrollableHeight);
        }
        else if (e.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right
                 or VirtualKey.PageUp or VirtualKey.PageDown or VirtualKey.W or VirtualKey.S)
        {
            Cancel();
        }
    }
}
