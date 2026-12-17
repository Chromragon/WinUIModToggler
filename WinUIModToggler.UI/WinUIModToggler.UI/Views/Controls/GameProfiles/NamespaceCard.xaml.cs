using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class NamespaceCard : UserControl
{
    public event RoutedEventHandler? Click;

    private void Card_Click(object sender, RoutedEventArgs e) => Click?.Invoke(this, e);
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(NamespaceListItemViewModel),
            typeof(NamespaceCard),
            new PropertyMetadata(null, OnViewModelChanged));

    public NamespaceListItemViewModel? ViewModel
    {
        get => (NamespaceListItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NamespaceCard card && e.NewValue is NamespaceListItemViewModel vm)
        {
            card.BindViewModel(vm);
        }
    }

    public NamespaceCard()
    {
        InitializeComponent();

        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is NamespaceListItemViewModel vm)
            {
                BindViewModel(vm);
            }
        };
    }

    private void BindViewModel(NamespaceListItemViewModel vm)
    {
        Card.Header = vm.RoutingKeyword;
        RoutingKeywordText.Text = vm.RoutingKeyword;
        SummaryText.Text = vm.Summary;
    }

    private void RenameFlyout_Opened(object? sender, object e)
    {
        ViewModel?.RenameForm.Reset();
        RenameSaveError.IsOpen = false;
    }

    private async void RenameConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
            await SettingsFormFlyout.SubmitAsync(vm.RenameForm, RenameFlyout, (Button)sender, RenameSaveError);
    }

    private void DeleteNamespace_Click(object sender, RoutedEventArgs e)
    {
        var confirmationFlyout = new Flyout
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight
        };

        confirmationFlyout.Content = CreateDeleteConfirmationContent(confirmationFlyout);
        confirmationFlyout.ShowAt(OptionsButton);
    }

    private FrameworkElement CreateDeleteConfirmationContent(Flyout confirmationFlyout)
    {
        var panel = new StackPanel
        {
            Spacing = 12,
            Style = (Style)Application.Current.Resources["SettingsFlyoutStackPanelStyle"]
        };

        var title = new TextBlock
        {
            Text = "Delete this namespace?",
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"]
        };

        var description = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["BodyTextBlockStyle"]
        };

        description.Inlines.Add(new Run
        {
            Text = "Are you sure you want to delete "
        });

        description.Inlines.Add(new Run
        {
            Text = ViewModel?.RoutingKeyword ?? RoutingKeywordText.Text,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        description.Inlines.Add(new Run
        {
            Text = "? This permanently removes the namespace, its dimensions, sections, and associated assets."
        });

        var confirmButton = new Button
        {
            Content = "Yes, Delete Namespace",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"]
        };

        confirmButton.Click += (_, _) =>
        {
            confirmationFlyout.Hide();
            var vm = ViewModel ?? DataContext as NamespaceListItemViewModel;
            vm?.DeleteNamespace();
        };

        panel.Children.Add(title);
        panel.Children.Add(description);
        panel.Children.Add(confirmButton);

        return panel;
    }
}
