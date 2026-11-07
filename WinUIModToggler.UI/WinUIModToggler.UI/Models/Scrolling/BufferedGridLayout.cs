namespace WinUIModToggler.UI.Models.Scrolling;

using System;
using System.Collections.Specialized;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

/// <summary>
/// A high-performance virtualizing grid layout for <see cref="ItemsRepeater"/> designed to eliminate
/// blank frames during fast animated scrolling through predictive forward buffering and O(1) index math.
/// </summary>
public sealed class BufferedGridLayout : VirtualizingLayout
{
    private double _lastRealizationTop = -1;
    private int _lastMeasuredFirstIndex = 0;
    private int _lastMeasuredLastIndex = 0;
    private readonly Stopwatch _sw = new();

    #region Dependency Properties

    public static readonly DependencyProperty ItemWidthProperty =
        DependencyProperty.Register(
            nameof(ItemWidth),
            typeof(double),
            typeof(BufferedGridLayout),
            new PropertyMetadata(250.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ItemHeightProperty =
        DependencyProperty.Register(
            nameof(ItemHeight),
            typeof(double),
            typeof(BufferedGridLayout),
            new PropertyMetadata(400.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ColumnSpacingProperty =
        DependencyProperty.Register(
            nameof(ColumnSpacing),
            typeof(double),
            typeof(BufferedGridLayout),
            new PropertyMetadata(16.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty RowSpacingProperty =
        DependencyProperty.Register(
            nameof(RowSpacing),
            typeof(double),
            typeof(BufferedGridLayout),
            new PropertyMetadata(16.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ForwardBufferRowsProperty =
        DependencyProperty.Register(
            nameof(ForwardBufferRows),
            typeof(int),
            typeof(BufferedGridLayout),
            new PropertyMetadata(3, OnLayoutPropertyChanged));

    public static readonly DependencyProperty BackwardBufferRowsProperty =
        DependencyProperty.Register(
            nameof(BackwardBufferRows),
            typeof(int),
            typeof(BufferedGridLayout),
            new PropertyMetadata(2, OnLayoutPropertyChanged));

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BufferedGridLayout layout)
        {
            try
            {
                layout.InvalidateMeasure();
            }
            catch
            {
                // Can throw if the layout has not yet been attached to an ItemsRepeater
            }
        }
    }

    #endregion

    #region Properties

    public double ItemWidth
    {
        get => (double)GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    public double ItemHeight
    {
        get => (double)GetValue(ItemHeightProperty);
        set => SetValue(ItemHeightProperty, value);
    }

    public double ColumnSpacing
    {
        get => (double)GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => (double)GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    public int ForwardBufferRows
    {
        get => (int)GetValue(ForwardBufferRowsProperty);
        set => SetValue(ForwardBufferRowsProperty, value);
    }

    public int BackwardBufferRows
    {
        get => (int)GetValue(BackwardBufferRowsProperty);
        set => SetValue(BackwardBufferRowsProperty, value);
    }

    #endregion

    #region Layout Overrides

    protected override void InitializeForContextCore(VirtualizingLayoutContext context)
    {
        try
        {
            base.InitializeForContextCore(context);
        }
        catch
        {
        }
    }

    protected override void UninitializeForContextCore(VirtualizingLayoutContext context)
    {
        try
        {
            base.UninitializeForContextCore(context);
        }
        catch
        {
        }
    }

    protected override void OnItemsChangedCore(
        VirtualizingLayoutContext context,
        object source,
        NotifyCollectionChangedEventArgs args)
    {
        try
        {
            base.OnItemsChangedCore(context, source, args);
        }
        catch
        {
        }

        InvalidateMeasure();
    }

    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        int itemCount = context.ItemCount;
        if (itemCount <= 0 || availableSize.Width <= 0)
        {
            return new Size(Math.Max(0, availableSize.Width), 0);
        }

        double width = double.IsInfinity(availableSize.Width) ? 1000 : availableSize.Width;
        double itemW = ItemWidth > 0 ? ItemWidth : 250;
        double itemH = ItemHeight > 0 ? ItemHeight : 400;
        double colSpace = ColumnSpacing >= 0 ? ColumnSpacing : 16;
        double rowSpace = RowSpacing >= 0 ? RowSpacing : 16;
        double rowPitch = itemH + rowSpace;

        int columns = Math.Max(1, (int)Math.Floor((width + colSpace) / (itemW + colSpace)));
        int totalRows = (int)Math.Ceiling((double)itemCount / columns);
        double totalHeight = Math.Max(0, (totalRows * rowPitch) - (totalRows > 0 ? rowSpace : 0));

        Rect realizationRect = context.RealizationRect;
        bool hasValidRect = !double.IsInfinity(realizationRect.Width)
            && !double.IsInfinity(realizationRect.Height)
            && !double.IsNaN(realizationRect.Width)
            && !double.IsNaN(realizationRect.Height)
            && realizationRect.Width > 0
            && realizationRect.Height > 0;

        if (!hasValidRect)
        {
            int initialCount = Math.Min(columns, itemCount);
            _lastMeasuredFirstIndex = 0;
            _lastMeasuredLastIndex = initialCount - 1;
            for (int i = 0; i < initialCount; i++)
            {
                var el = context.GetOrCreateElementAt(i);
                el.Measure(new Size(itemW, itemH));
            }
            return new Size(width, totalHeight);
        }

        // Trace rapid jumps / velocity
        int fBuffer = ForwardBufferRows;
        int bBuffer = BackwardBufferRows;

        if (_lastRealizationTop >= 0)
        {
            double deltaY = realizationRect.Y - _lastRealizationTop;
            if (deltaY > 50) // scrolling DOWN
            {
                fBuffer = ForwardBufferRows + 2; // Extra anticipation ahead
                bBuffer = Math.Max(1, BackwardBufferRows - 1);
            }
            else if (deltaY < -50) // scrolling UP
            {
                fBuffer = Math.Max(1, ForwardBufferRows - 1);
                bBuffer = BackwardBufferRows + 2; // Extra anticipation behind
            }

            if (Math.Abs(deltaY) >= 400)
            {
                Debug.WriteLine($"[BufferedGrid] == FAST SCROLL/JUMP == Y={_lastRealizationTop:F0} -> {realizationRect.Y:F0} (delta={deltaY:F0}px)");
            }
        }
        _lastRealizationTop = realizationRect.Y;

        // Calculate visible row range
        int firstRow = Math.Max(0, (int)Math.Floor(realizationRect.Top / rowPitch));
        int lastRow = Math.Min(totalRows - 1, (int)Math.Ceiling(realizationRect.Bottom / rowPitch));

        int bufferedFirstRow = Math.Max(0, firstRow - bBuffer);
        int bufferedLastRow = Math.Min(totalRows - 1, lastRow + fBuffer);

        int firstIndex = bufferedFirstRow * columns;
        int lastIndex = Math.Min(itemCount - 1, (bufferedLastRow + 1) * columns - 1);

        if (bufferedFirstRow > bufferedLastRow || firstIndex > lastIndex)
        {
            _lastMeasuredFirstIndex = 0;
            _lastMeasuredLastIndex = -1;
            return new Size(width, totalHeight);
        }

        _lastMeasuredFirstIndex = firstIndex;
        _lastMeasuredLastIndex = lastIndex;

        _sw.Restart();
        int measuredCount = 0;
        for (int i = firstIndex; i <= lastIndex; i++)
        {
            var element = context.GetOrCreateElementAt(i);
            element.Measure(new Size(itemW, itemH));
            measuredCount++;
        }
        _sw.Stop();

        Debug.WriteLine($"[BufferedGrid] Measure: Items={itemCount}, RealizationY={realizationRect.Y:F0}..{realizationRect.Bottom:F0}, Rows=[{firstRow}..{lastRow}], BufferRows=[{bufferedFirstRow}..{bufferedLastRow}], Realized={measuredCount} (indices [{firstIndex}..{lastIndex}]), Elapsed={_sw.ElapsedMilliseconds}ms");

        return new Size(width, totalHeight);
    }

    protected override Size ArrangeOverride(VirtualizingLayoutContext context, Size finalSize)
    {
        int itemCount = context.ItemCount;
        if (itemCount <= 0 || finalSize.Width <= 0)
        {
            return finalSize;
        }

        double width = finalSize.Width;
        double itemW = ItemWidth > 0 ? ItemWidth : 250;
        double itemH = ItemHeight > 0 ? ItemHeight : 400;
        double colSpace = ColumnSpacing >= 0 ? ColumnSpacing : 16;
        double rowSpace = RowSpacing >= 0 ? RowSpacing : 16;
        double rowPitch = itemH + rowSpace;

        int columns = Math.Max(1, (int)Math.Floor((width + colSpace) / (itemW + colSpace)));
        int totalRows = (int)Math.Ceiling((double)itemCount / columns);

        // Center grid columns within available width
        double totalContentWidth = (columns * itemW) + ((columns - 1) * colSpace);
        double startX = Math.Max(0, (width - totalContentWidth) / 2.0);

        if (_lastMeasuredFirstIndex > _lastMeasuredLastIndex || _lastMeasuredLastIndex < 0)
        {
            return finalSize;
        }

        int firstIndex = Math.Clamp(_lastMeasuredFirstIndex, 0, itemCount - 1);
        int lastIndex = Math.Clamp(_lastMeasuredLastIndex, firstIndex, itemCount - 1);

        for (int i = firstIndex; i <= lastIndex; i++)
        {
            var element = context.GetOrCreateElementAt(i);
            int row = i / columns;
            int col = i % columns;

            double x = startX + (col * (itemW + colSpace));
            double y = row * rowPitch;

            element.Arrange(new Rect(x, y, itemW, itemH));
        }

        return finalSize;
    }

    #endregion
}
