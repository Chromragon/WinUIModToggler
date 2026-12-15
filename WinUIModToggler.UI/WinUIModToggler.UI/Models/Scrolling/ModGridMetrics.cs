using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Models.Scrolling;

public static class ModGridMetrics
{
    public static GridLength SidebarWidth { get; } = new(250);

    internal static (LaunchWindowSize Minimum, int MaxExtraWidth)? FitWindow(
        CardRootElement root, int columns, int rows, double chromeWidth, double chromeHeight, double scale)
    {
        var (layout, margin) = Read(root);
        double horizontalInset = chromeWidth + SidebarWidth.Value;
        double width = horizontalInset + layout.WidthForColumns(columns);
        double height = chromeHeight + margin.Top + margin.Bottom + rows * layout.RowPitch - layout.VerticalSpacing;
        double nextColumnWidth = width + layout.ItemWidth + layout.HorizontalSpacing;

        // The native window is sized in whole pixels. Keep both ends inside the column thresholds.
        double minimumWidth = ToLogicalLimit(Math.Ceiling(width * scale), scale, minimum: true);
        double minimumHeight = ToLogicalLimit(Math.Ceiling(height * scale), scale, minimum: true);
        double maximumWidth = ToLogicalLimit(Math.Ceiling(nextColumnWidth * scale) - 1, scale, minimum: false);
        if (minimumWidth is not (> 0 and <= int.MaxValue) ||
            minimumHeight is not (> 0 and <= int.MaxValue) || !(maximumWidth >= minimumWidth))
            return null;

        return (new LaunchWindowSize((int)minimumWidth, (int)minimumHeight),
            (int)(Math.Min(maximumWidth, int.MaxValue) - minimumWidth));
    }

    private static double ToLogicalLimit(double pixels, double scale, bool minimum)
    {
        // Match the midpoint-to-even rounding used by WindowPlacementHelper.
        if (minimum)
        {
            double logical = Math.Ceiling((pixels - 0.5) / scale);
            return Math.Round(logical * scale) < pixels ? logical + 1 : logical;
        }

        double limit = Math.Floor((pixels + 0.5) / scale);
        return Math.Round(limit * scale) > pixels ? limit - 1 : limit;
    }

    internal static BrowseGridLayout Apply(ItemsRepeater repeater, CardRootElement root)
    {
        var (metrics, margin) = Read(root);
        repeater.Margin = margin;
        if (repeater.Layout is UniformGridLayout layout)
        {
            layout.MinItemWidth = metrics.ItemWidth;
            layout.MinItemHeight = metrics.ItemHeight;
            layout.MinColumnSpacing = metrics.HorizontalSpacing;
            layout.MinRowSpacing = metrics.VerticalSpacing;
            layout.ItemsJustification = root.GridItemsJustification switch
            {
                CardGridItemsJustification.Start => UniformGridLayoutItemsJustification.Start,
                CardGridItemsJustification.End => UniformGridLayoutItemsJustification.End,
                CardGridItemsJustification.SpaceAround => UniformGridLayoutItemsJustification.SpaceAround,
                CardGridItemsJustification.SpaceBetween => UniformGridLayoutItemsJustification.SpaceBetween,
                CardGridItemsJustification.SpaceEvenly => UniformGridLayoutItemsJustification.SpaceEvenly,
                _ => UniformGridLayoutItemsJustification.Center
            };
        }

        return metrics;
    }

    internal static (BrowseGridLayout Layout, Thickness Margin) Read(CardRootElement root)
    {
        var margin = root.GridMargin ?? new CardSpacingThickness(16);
        var padding = new Thickness(Math.Max(0, margin.Left), Math.Max(0, margin.Top),
            Math.Max(0, margin.Right), Math.Max(0, margin.Bottom));
        return (new BrowseGridLayout(root.Width ?? 250, root.Height ?? 400, Math.Max(0, root.GridColumnSpacing),
            Math.Max(0, root.GridRowSpacing), padding.Top, padding.Left + padding.Right), padding);
    }
}
