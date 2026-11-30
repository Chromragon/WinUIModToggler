using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace WinUIModToggler.UI.Views.Controls.Common;

[ContentProperty(Name = nameof(CardContent))]
public sealed partial class SettingsCard : UserControl
{
    [GeneratedDependencyProperty]
    public partial string? Header { get; set; }

    [GeneratedDependencyProperty]
    public partial string? Description { get; set; }

    [GeneratedDependencyProperty]
    public partial IconElement? HeaderIcon { get; set; }

    [GeneratedDependencyProperty]
    public partial UIElement? HeaderContent { get; set; }

    [GeneratedDependencyProperty]
    public partial object? CardContent { get; set; }

    [GeneratedDependencyProperty]
    public partial bool IsClickEnabled { get; set; }

    [GeneratedDependencyProperty]
    public partial IconElement? ActionIcon { get; set; }

    [GeneratedDependencyProperty(DefaultValue = true)]
    public partial bool IsActionIconVisible { get; set; }

    public event RoutedEventHandler? Click;

    public SettingsCard() => InitializeComponent();

    private void CardButton_Click(object sender, RoutedEventArgs args)
    {
        if (IsClickEnabled)
            Click?.Invoke(this, args);
    }

    private Visibility GetPassiveSurfaceVisibility(bool isClickEnabled) =>
        isClickEnabled ? Visibility.Collapsed : Visibility.Visible;

    private Visibility GetActionIconVisibility(bool isClickEnabled, bool isActionIconVisible) =>
        isClickEnabled && isActionIconVisible ? Visibility.Visible : Visibility.Collapsed;
}
