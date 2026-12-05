using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class SettingsExpanderPresenter : Expander
{
    [GeneratedDependencyProperty]
    public partial Brush? HeaderBackground { get; set; }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (GetTemplateChild("ExpanderHeader") is ToggleButton header)
        {
            // Resolve Toolkit visual-state brushes in this expander's theme scope.
            header.Style = (Style)Resources["SettingsExpanderHeaderDownStyle"];
            header.SetBinding(Control.BackgroundProperty, new Binding
            {
                Source = this,
                Path = new PropertyPath(nameof(HeaderBackground))
            });
        }
    }
}
