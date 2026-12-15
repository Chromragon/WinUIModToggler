using Microsoft.UI.Windowing;
using Windows.Graphics;
using System;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Utilities;

internal static class WindowPlacementHelper
{
    public static void Center(AppWindow window, int width, int height)
    {
        var area = GetWorkArea(window);

        int x = area.X + (area.Width - width) / 2;
        int y = area.Y + (area.Height - height) / 2;

        window.MoveAndResize(new RectInt32(x, y, width, height));
    }

    internal static RectInt32 GetWorkArea(AppWindow window) =>
        DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Primary).WorkArea;

    internal static void ApplySize(AppWindow window, LaunchWindowSize size, double scale, bool center)
    {
        var area = GetWorkArea(window);
        int width = (int)Math.Clamp(Math.Round(size.Width * scale), 1, area.Width);
        int height = (int)Math.Clamp(Math.Round(size.Height * scale), 1, area.Height);
        var position = window.Position;
        int x = center ? area.X + (area.Width - width) / 2 : Math.Clamp(position.X, area.X, area.X + area.Width - width);
        int y = center ? area.Y + (area.Height - height) / 2 : Math.Clamp(position.Y, area.Y, area.Y + area.Height - height);
        window.MoveAndResize(new RectInt32(x, y, width, height));
    }
}