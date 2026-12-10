using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class VisibilitySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial VisibilitySectionViewModel? ViewModel { get; set; }

    public VisibilitySectionControl()
    {
        this.InitializeComponent();
    }

    private void AddConditionFlyout_Opening(object sender, object e)
    {
        if (sender is not MenuFlyout flyout || ViewModel is not { } viewModel)
            return;

        flyout.Items.Clear();
        foreach (var option in viewModel.GetAvailableConditions())
        {
            var item = new MenuFlyoutItem { Text = option.Label };
            item.Click += (_, _) => viewModel.AddCondition(option);
            flyout.Items.Add(item);
        }
    }

    private void RemoveCondition_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: VisibilityConditionOption option })
            ViewModel?.RemoveCondition(option);
    }
}
