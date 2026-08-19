using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIModToggler.UI.Utilities;

public static class ListViewVirtualizationHelper
{
    /// <summary>
    /// Processes a standard 3-phase (0 to 2) container lifecycle update for a virtualized control template.
    /// Assumes the DataTemplate root is the target control.
    /// </summary>
    public static void ProcessPhasedUpdate<TItem, TControl>(
        ContainerContentChangingEventArgs args,
        Action<TControl, TItem, uint> updateAction)
        where TItem : class
        where TControl : class
    {
        if (args.Item is not TItem item)
            return;

        if (args.ItemContainer.ContentTemplateRoot is not TControl control)
            return;

        updateAction(control, item, args.Phase);

        if (args.Phase < 2)
        {
            args.RegisterUpdateCallback((_, nextArgs) =>
                ProcessPhasedUpdate(nextArgs, updateAction));
        }
    }
}