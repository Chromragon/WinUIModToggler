using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace WinUIModToggler.UI.Views.Controls.Common;

[ContentProperty(Name = nameof(ExpandedContent))]
public sealed partial class SettingsExpander : UserControl
{
    [GeneratedDependencyProperty]
    public partial string? Header { get; set; }

    [GeneratedDependencyProperty]
    public partial string? Description { get; set; }

    [GeneratedDependencyProperty]
    public partial IconElement? HeaderIcon { get; set; }

    [GeneratedDependencyProperty]
    public partial object? HeaderContent { get; set; }

    [GeneratedDependencyProperty]
    public partial object? ExpandedContent { get; set; }

    [GeneratedDependencyProperty]
    public partial bool IsExpanded { get; set; }

    public SettingsExpander() => InitializeComponent();
}
