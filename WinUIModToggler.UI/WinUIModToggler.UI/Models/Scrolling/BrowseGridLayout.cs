namespace WinUIModToggler.UI.Models.Scrolling;

using System;

public readonly record struct BrowseGridLayout(
    double ItemWidth = 250,
    double ItemHeight = 400,
    double HorizontalSpacing = 16,
    double VerticalSpacing = 16,
    double TopMargin = 16,
    double HorizontalMargin = 32)
{
    public double RowPitch => ItemHeight + VerticalSpacing;

    public double WidthForColumns(int columns) =>
        HorizontalMargin + columns * ItemWidth + (columns - 1) * HorizontalSpacing;

    public int CalculateColumns(double availableWidth)
    {
        double innerWidth = Math.Max(0, availableWidth - HorizontalMargin);
        if (innerWidth <= 0) return 1;

        int columns = (int)Math.Floor((innerWidth + HorizontalSpacing) / (ItemWidth + HorizontalSpacing));
        return Math.Max(1, columns);
    }

    public int CalculateTotalRows(int itemCount, int columns)
    {
        if (itemCount <= 0 || columns <= 0) return 0;
        return (int)Math.Ceiling((double)itemCount / columns);
    }

    public double GetOffsetForIndex(int index, int columns, double scrollableHeight)
    {
        if (index < 0 || columns <= 0) return 0;

        int row = index / columns;
        return Math.Clamp(row * RowPitch, 0, scrollableHeight);
    }

    public double CalculateNextScrollOffset(
        ScrollDirection direction,
        double currentOffset,
        double viewportWidth,
        double viewportHeight,
        double scrollableHeight,
        int totalItems)
    {
        if (viewportWidth <= 0) return currentOffset;

        const double epsilon = 2.0;

        if (direction == ScrollDirection.Down && currentOffset >= scrollableHeight - epsilon)
            return currentOffset;

        if (direction == ScrollDirection.Up && currentOffset <= epsilon)
            return currentOffset;

        int columns = CalculateColumns(viewportWidth);
        int totalRows = CalculateTotalRows(totalItems, columns);
        int maxRow = Math.Max(0, totalRows - 1);

        double currentBottom = currentOffset + viewportHeight;

        double targetOffset = direction switch
        {
            ScrollDirection.Down => CalculateNextRowTargetOffset(currentOffset, currentBottom, viewportHeight, maxRow),
            ScrollDirection.Up => CalculatePreviousRowTargetOffset(currentOffset, maxRow),
            _ => currentOffset
        };

        return Math.Clamp(targetOffset, 0, scrollableHeight);
    }

    private double CalculateNextRowTargetOffset(
        double currentOffset,
        double currentBottom,
        double viewportHeight,
        int maxRow)
    {
        const double epsilon = 2.0;
        int lastFullyVisibleRow = -1;
        int firstPartiallyVisibleBottomRow = -1;

        for (int r = 0; r <= maxRow; r++)
        {
            double rowTop = TopMargin + (r * RowPitch);
            double rowBottom = rowTop + ItemHeight;

            if (rowTop >= currentOffset - epsilon && rowBottom <= currentBottom + epsilon)
            {
                lastFullyVisibleRow = r;
                continue;
            }

            if (rowTop < currentBottom - epsilon && rowBottom > currentBottom + epsilon)
            {
                firstPartiallyVisibleBottomRow = r;
                break;
            }
        }

        if (firstPartiallyVisibleBottomRow != -1)
        {
            double rowBottom = TopMargin + (firstPartiallyVisibleBottomRow * RowPitch) + ItemHeight;
            return rowBottom + VerticalSpacing - viewportHeight;
        }

        if (lastFullyVisibleRow != -1 && lastFullyVisibleRow < maxRow)
        {
            int nextRow = lastFullyVisibleRow + 1;
            double nextRowBottom = TopMargin + (nextRow * RowPitch) + ItemHeight;
            return nextRowBottom + VerticalSpacing - viewportHeight;
        }

        return currentOffset + RowPitch;
    }

    private double CalculatePreviousRowTargetOffset(double currentOffset, int maxRow)
    {
        const double epsilon = 2.0;
        int firstVisibleRow = -1;
        bool isTopRowCutOff = false;

        for (int r = 0; r <= maxRow; r++)
        {
            double rowTop = TopMargin + (r * RowPitch);
            double rowBottom = rowTop + ItemHeight;

            if (rowTop < currentOffset - epsilon && rowBottom > currentOffset + epsilon)
            {
                firstVisibleRow = r;
                isTopRowCutOff = true;
                break;
            }

            if (rowTop >= currentOffset - epsilon)
            {
                firstVisibleRow = r;
                break;
            }
        }

        int targetRow = isTopRowCutOff ? firstVisibleRow : Math.Max(0, firstVisibleRow - 1);

        if (targetRow == 0) return 0;

        return (TopMargin + (targetRow * RowPitch)) - VerticalSpacing;
    }
}
