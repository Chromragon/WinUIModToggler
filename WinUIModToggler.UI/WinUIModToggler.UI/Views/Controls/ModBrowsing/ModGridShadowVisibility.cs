using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using System.Linq;
using Windows.Foundation;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

internal sealed class ModGridShadowVisibility
{
    private readonly ItemsRepeater _repeater;
    private Rect? _viewport;
    private bool _hasCardShadows;

    public ModGridShadowVisibility(ItemsRepeater repeater)
    {
        _repeater = repeater;
        repeater.Loaded += (_, _) => repeater.LayoutUpdated += OnLayoutUpdated;
        repeater.Unloaded += (_, _) =>
        {
            repeater.LayoutUpdated -= OnLayoutUpdated;
            _viewport = null;
        };
    }

    public void UpdateTheme(CardRootElement root) => _hasCardShadows = HasCardShadows(root);

    public void UpdateViewport(Rect viewport)
    {
        _viewport = viewport;
        SyncShadows();
    }

    private void OnLayoutUpdated(object? sender, object e) => SyncShadows();

    private void SyncShadows()
    {
        if (!_hasCardShadows || _viewport is not { } viewport)
            return;

        bool emptyViewport = viewport.Width <= 0 || viewport.Height <= 0;
        foreach (var card in ModCardTransitionProvider.GetRealizedCards(_repeater))
        {
            var slot = LayoutInformation.GetLayoutSlot(card);
            if (slot.Height <= 0)
                continue;

            // Use the repeater's row bounds so every card crosses the cutoff together.
            card.SetShadowsOutsideViewport(emptyViewport || slot.Bottom <= viewport.Top || slot.Top >= viewport.Bottom);
        }
    }

    private static bool HasCardShadows(CardElementDefinition element) =>
        element is ICardShadowElement { ShadowEnabled: true } || element.Children.Any(HasCardShadows);
}
