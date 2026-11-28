using CommunityToolkit.WinUI;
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
    public partial object? CardContent { get; set; }

    public SettingsCard() => InitializeComponent();
}
