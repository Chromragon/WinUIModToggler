using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

/// <summary>
/// Resolves effective layout dimensions for elements inside a <see cref="CardStyle2"/> tree.
/// </summary>
public static class CardStyle2LayoutHelper
{
    public const double DefaultCardWidth = 250.0;
    public const double DefaultCardHeight = 400.0;

    /// <summary>
    /// Computes the effective width and height of the <see cref="CardElementType.FlipView"/>
    /// slot in the specified card style by resolving explicit bounds or subtracting ancestor
    /// borders, padding, and margins along stretched axes.
    /// </summary>
    public static (double Width, double Height) ResolveFlipViewDimensions(CardStyle2? style)
    {
        if (style?.Root is not { } root)
            return (DefaultCardWidth, DefaultCardHeight);

        double rootWidth = IsPositive(root.Width) ? root.Width!.Value : DefaultCardWidth;
        double rootHeight = IsPositive(root.Height) ? root.Height!.Value : DefaultCardHeight;

        var path = new List<CardElementDefinition>();
        if (!TryFindElementPath(root, CardElementType.FlipView, path))
            return (rootWidth, rootHeight);

        double availWidth = Math.Max(0.0, rootWidth - (root.BorderThickness * 2.0) - root.Padding.Left - root.Padding.Right);
        double availHeight = Math.Max(0.0, rootHeight - (root.BorderThickness * 2.0) - root.Padding.Top - root.Padding.Bottom);

        for (int i = 1; i < path.Count - 1; i++)
        {
            if (path[i] is not CardStackElement stack)
                continue;

            double boxWidth = IsPositive(stack.Width)
                ? stack.Width!.Value
                : Math.Max(0.0, availWidth - stack.Margin.Left - stack.Margin.Right);
            double boxHeight = IsPositive(stack.Height)
                ? stack.Height!.Value
                : Math.Max(0.0, availHeight - stack.Margin.Top - stack.Margin.Bottom);

            availWidth = Math.Max(0.0, boxWidth - (stack.BorderThickness * 2.0) - stack.Padding.Left - stack.Padding.Right);
            availHeight = Math.Max(0.0, boxHeight - (stack.BorderThickness * 2.0) - stack.Padding.Top - stack.Padding.Bottom);
        }

        CardElementDefinition flipView = path[^1];
        double flipWidth = IsPositive(flipView.Width)
            ? flipView.Width!.Value
            : Math.Max(0.0, availWidth - flipView.Margin.Left - flipView.Margin.Right);
        double flipHeight = IsPositive(flipView.Height)
            ? flipView.Height!.Value
            : Math.Max(0.0, availHeight - flipView.Margin.Top - flipView.Margin.Bottom);

        return (
            flipWidth > 0.0 ? flipWidth : rootWidth,
            flipHeight > 0.0 ? flipHeight : rootHeight);
    }

    private static bool TryFindElementPath(
        CardElementDefinition current,
        CardElementType targetType,
        List<CardElementDefinition> path)
    {
        path.Add(current);

        if (current.ElementType == targetType)
            return true;

        foreach (CardElementDefinition child in current.Children)
        {
            if (TryFindElementPath(child, targetType, path))
                return true;
        }

        path.RemoveAt(path.Count - 1);
        return false;
    }

    private static bool IsPositive(double? value) =>
        value is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0.0;
}
