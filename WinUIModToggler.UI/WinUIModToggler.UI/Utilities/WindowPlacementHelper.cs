using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace WinUIModToggler.UI.Utilities;

internal static class WindowPlacementHelper
{
    public static void Center(AppWindow window, int width, int height)
    {
        var displayArea = DisplayArea.GetFromWindowId(
            window.Id,
            DisplayAreaFallback.Primary);

        var area = displayArea.WorkArea;

        int x = area.X + (area.Width - width) / 2;
        int y = area.Y + (area.Height - height) / 2;

        window.MoveAndResize(new RectInt32(x, y, width, height));
    }
}