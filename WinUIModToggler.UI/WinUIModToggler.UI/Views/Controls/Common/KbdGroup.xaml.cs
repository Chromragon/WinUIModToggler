using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System.Collections.Generic;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class KbdGroup : UserControl
{
    private IReadOnlyList<KbdKey>? _keys;

    public IReadOnlyList<KbdKey>? Keys
    {
        get => _keys;
        set
        {
            _keys = value;
            KeycapsPanel.Children.Clear();

            // Keep the key list managed and pass only the rendered elements to XAML.
            if (value is null)
                return;

            foreach (var key in value)
                KeycapsPanel.Children.Add(CreateKeycap(key));
        }
    }

    public KbdGroup()
    {
        InitializeComponent();
    }

    private Border CreateKeycap(KbdKey key)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (key.ShowWindowsLogo)
        {
            var logo = (PathIcon)((DataTemplate)Resources["WindowsKeyLogoTemplate"]).LoadContent();
            AutomationProperties.SetName(logo, key.Label);
            content.Children.Add(logo);
        }

        if (key.DisplayText is { } text)
            content.Children.Add(new TextBlock { Text = text, Style = (Style)Resources["KeycapTextStyle"] });

        return new Border { Child = content, Style = (Style)Resources["KeycapBorderStyle"] };
    }
}
