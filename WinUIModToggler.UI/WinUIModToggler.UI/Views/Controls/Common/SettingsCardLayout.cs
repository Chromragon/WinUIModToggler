using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using Windows.Foundation;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class SettingsCardLayout : Panel
{
    // The card's padding and border sit outside this panel's available width.
    private const double CardHorizontalInset = 2 * (16 + 1);
    private const double WrapWidth = 476 - CardHorizontalInset;
    private const double HideIconWidth = 286 - CardHorizontalInset;
    private const double IconMarginLeft = 2;
    private const double IconMarginRight = 20;
    private const double ContentColumnGap = 24;
    private const double ContentRowGap = 8;
    private const double MinimumHeaderWidth = 120;

    private bool _showIcon;
    private bool _wrapContent;

    // The card template supplies these children in paint and reading order.
    private UIElement Icon => Children[0];
    private UIElement Heading => Children[1];
    private UIElement Action => Children[2];

    private double IconSpace => _showIcon && Icon.DesiredSize.Width > 0
        ? IconMarginLeft + Icon.DesiredSize.Width + IconMarginRight
        : 0;

    private double HeadingHeight => Math.Max(_showIcon ? Icon.DesiredSize.Height : 0, Heading.DesiredSize.Height);
    private double ColumnGap => Action.DesiredSize.Width > 0 && Heading.DesiredSize.Width > 0 ? ContentColumnGap : 0;
    private double RowGap => HeadingHeight > 0 && Action.DesiredSize.Height > 0 ? ContentRowGap : 0;

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = availableSize.Width;
        _showIcon = width >= HideIconWidth;
        Icon.Measure(_showIcon ? new Size(width, double.PositiveInfinity) : new Size(0, 0));

        double textWidth = Math.Max(0, width - IconSpace);
        Action.Measure(new Size(textWidth, double.PositiveInfinity));
        Heading.Measure(new Size(textWidth, double.PositiveInfinity));

        double actionWidth = Action.DesiredSize.Width;
        double gap = ColumnGap;
        double requiredWidth = Math.Min(MinimumHeaderWidth, Heading.DesiredSize.Width) + gap + actionWidth;
        _wrapContent = actionWidth > 0 && (width < WrapWidth || requiredWidth > textWidth);

        if (_wrapContent)
        {
            return new Size(
                IconSpace + Math.Max(Heading.DesiredSize.Width, actionWidth),
                HeadingHeight + RowGap + Action.DesiredSize.Height);
        }

        if (actionWidth > 0)
            Heading.Measure(new Size(Math.Max(0, textWidth - actionWidth - gap), double.PositiveInfinity));

        return new Size(
            IconSpace + Heading.DesiredSize.Width + gap + actionWidth,
            Math.Max(HeadingHeight, Action.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double textStart = Math.Min(IconSpace, finalSize.Width);
        double textWidth = finalSize.Width - textStart;
        double actionWidth = Math.Min(Action.DesiredSize.Width, textWidth);
        double actionHeight = Action.DesiredSize.Height;
        double headingHeight = _wrapContent ? HeadingHeight : finalSize.Height;
        double height = _wrapContent ? headingHeight + RowGap + actionHeight : finalSize.Height;
        double top = Math.Max(0, (finalSize.Height - height) / 2);

        if (textStart > 0)
            ArrangeCentered(Icon, IconMarginLeft, top, Icon.DesiredSize.Width, headingHeight);
        else
            Icon.Arrange(new Rect(0, 0, 0, 0));

        double headingWidth = _wrapContent ? textWidth : Math.Max(0, textWidth - actionWidth - ColumnGap);
        ArrangeCentered(Heading, textStart, top, headingWidth, headingHeight);

        if (_wrapContent)
            Action.Arrange(new Rect(textStart, top + headingHeight + RowGap, actionWidth, actionHeight));
        else
            ArrangeCentered(Action, finalSize.Width - actionWidth, top, actionWidth, headingHeight);

        return finalSize;
    }

    private static void ArrangeCentered(UIElement element, double left, double top, double width, double rowHeight)
    {
        double height = Math.Min(rowHeight, element.DesiredSize.Height);
        element.Arrange(new Rect(left, top + (rowHeight - height) / 2, width, height));
    }
}
