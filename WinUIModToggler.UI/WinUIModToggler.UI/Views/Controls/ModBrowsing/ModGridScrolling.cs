using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal static class ModGridScrolling
{
    internal static async Task ScrollToTopAsync(ScrollView scrollView, ItemsRepeater repeater, CancellationToken cancellationToken)
    {
        if (!repeater.IsLoaded || scrollView.VerticalOffset <= 0.5)
            return;

        // ScrollTo queues a view change even with scrolling animation disabled.
        // Wait for a frame with the first card laid out in the top viewport.
        var atTop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CompositionTarget.Rendering += OnRendering;
        try
        {
            int scrollId = scrollView.ScrollTo(0, 0,
                new ScrollingScrollOptions(ScrollingAnimationMode.Disabled, ScrollingSnapPointsMode.Ignore));
            if (scrollId >= 0)
                await atTop.Task.WaitAsync(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
        catch (TimeoutException)
        {
            // Apply the collection change even if the scroll request could not reach the top.
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        void OnRendering(object? sender, object args)
        {
            if (!repeater.IsLoaded || (scrollView.VerticalOffset <= 0.5 &&
                repeater.TryGetElement(0) is ModCard firstCard &&
                repeater.ItemTransitionProvider is ModCardTransitionProvider { Viewport: { } viewport } &&
                ModCardTransitionProvider.Overlaps(viewport, LayoutInformation.GetLayoutSlot(firstCard))))
            {
                atTop.TrySetResult();
            }
        }
    }
}
