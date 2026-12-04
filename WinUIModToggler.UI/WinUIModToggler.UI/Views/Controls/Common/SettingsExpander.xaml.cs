using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Hosting;
using System.Numerics;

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

    public SettingsExpander() => InitializeComponent();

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
