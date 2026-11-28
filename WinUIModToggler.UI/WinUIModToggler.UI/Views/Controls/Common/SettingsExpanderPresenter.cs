using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using System;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class SettingsExpanderPresenter : Expander
{
    private static readonly Lazy<Style> HeaderStyle = new(static () =>
    {
        var resources = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///CommunityToolkit.WinUI.Controls.SettingsControls/SettingsExpander/SettingsExpander.xaml")
        };
        return (Style)resources["SettingsExpanderHeaderDownStyle"];
    });

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        // Share the Toolkit toggle visuals while the header content uses our measured SettingsCard.
        if (GetTemplateChild("ExpanderHeader") is ToggleButton header)
            header.Style = HeaderStyle.Value;
    }
}
