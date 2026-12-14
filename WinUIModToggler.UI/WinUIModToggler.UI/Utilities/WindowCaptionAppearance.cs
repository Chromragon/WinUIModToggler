using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace WinUIModToggler.UI.Utilities;

internal static class WindowCaptionAppearance
{
    internal const double InactiveContentOpacity = 0.55;

    internal static void Attach(Window window, FrameworkElement root)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
            return;

        bool closed = false;
        bool updateQueued = false;

        // Apply native caption colors after WinUI finishes propagating the theme or focus change.
        void QueueUpdate()
        {
            if (closed || updateQueued)
                return;

            updateQueued = window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                updateQueued = false;
                if (!closed)
                    Apply(window.AppWindow.TitleBar, root.ActualTheme);
            });
        }

        root.ActualThemeChanged += (_, _) => QueueUpdate();
        window.Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
                QueueUpdate();
        };
        window.Closed += (_, _) => closed = true;
        QueueUpdate();
    }

    private static void Apply(AppWindowTitleBar titleBar, ElementTheme actualTheme)
    {
        Color glyph = actualTheme == ElementTheme.Light ? Colors.Black : Colors.White;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = glyph;
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(51, glyph.R, glyph.G, glyph.B);
    }
}
