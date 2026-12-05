using CommunityToolkit.WinUI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using System;
using System.Numerics;
using Windows.Foundation;

namespace WinUIModToggler.UI.Views.Controls.Common;

[ContentProperty(Name = nameof(ExpandedContent))]
public sealed partial class SettingsExpander : UserControl
{
    [GeneratedDependencyProperty]
    public partial string? Header { get; set; }

    [GeneratedDependencyProperty]
    public partial string? Description { get; set; }

    [GeneratedDependencyProperty]
    public partial IconElement? HeaderIcon { get; set; }

    [GeneratedDependencyProperty(DefaultValue = 20d)]
    public partial double HeaderIconMaxSize { get; set; }

    [GeneratedDependencyProperty(DefaultValueCallback = nameof(CreateDefaultHeaderIconMargin))]
    public partial Thickness HeaderIconMargin { get; set; }

    [GeneratedDependencyProperty]
    public partial object? HeaderContent { get; set; }

    [GeneratedDependencyProperty]
    public partial object? ExpandedContent { get; set; }

    [GeneratedDependencyProperty]
    public partial bool IsExpanded { get; set; }

    [GeneratedDependencyProperty(DefaultValue = true)]
    public partial bool RevealOnExpand { get; set; }

    private int _revealVersion;

    public SettingsExpander()
    {
        InitializeComponent();
        Presenter.Expanding += (_, _) =>
        {
            CancelReveal();
            if (RevealOnExpand && IsLoaded)
                SizeChanged += SettingsExpander_SizeChanged;
        };
        Presenter.Collapsed += (_, _) => CancelReveal();
        Unloaded += (_, _) => CancelReveal();
    }

    private void SettingsExpander_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Height <= e.PreviousSize.Height)
            return;

        SizeChanged -= SettingsExpander_SizeChanged;
        int version = _revealVersion;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (version == _revealVersion && RevealOnExpand && IsLoaded && Presenter.IsExpanded)
                RevealExpandedCard();
        });
    }

    private void CancelReveal()
    {
        _revealVersion++;
        SizeChanged -= SettingsExpander_SizeChanged;
    }

    private void RevealExpandedCard()
    {
        var parent = VisualTreeHelper.GetParent(this);
        while (parent is not null && parent is not ScrollViewer)
            parent = VisualTreeHelper.GetParent(parent);

        if (parent is not ScrollViewer scrollViewer || scrollViewer.ViewportHeight <= 0)
            return;

        var bounds = TransformToVisual(scrollViewer).TransformBounds(new Rect(0, 0, ActualWidth, ActualHeight));
        double clippedHeight = bounds.Bottom - scrollViewer.ViewportHeight;

        // Reveal the clipped rows when they fit, and keep the header visible for tall content.
        double scrollBy = Math.Min(clippedHeight, bounds.Top);
        if (scrollBy > 0.5)
        {
            scrollViewer.ChangeView(null, scrollViewer.VerticalOffset + scrollBy, null, disableAnimation: false);
        }
    }

    private void ExpandedBody_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0)
            return;

        var visual = ElementCompositionPreview.GetElementVisual((UIElement)sender);
        var radius = Presenter.CornerRadius;
        var clip = visual.Compositor.CreateRectangleClip(
            0, 0, (float)e.NewSize.Width, (float)e.NewSize.Height,
            Vector2.Zero, Vector2.Zero,
            new Vector2((float)radius.BottomRight),
            new Vector2((float)radius.BottomLeft));
        visual.Clip = clip;
    }

    private static object CreateDefaultHeaderIconMargin() => SettingsCard.CreateDefaultHeaderIconMargin();
}
