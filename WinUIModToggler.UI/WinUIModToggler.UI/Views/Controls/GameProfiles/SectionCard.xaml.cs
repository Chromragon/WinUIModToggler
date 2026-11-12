using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class SectionCard : SettingsCard
{
    private readonly SectionIconCacheService _sectionIconCacheService;

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(SectionListItemViewModel),
            typeof(SectionCard),
            new PropertyMetadata(null, OnViewModelChanged));

    public SectionListItemViewModel? ViewModel
    {
        get => (SectionListItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SectionCard card && e.NewValue is SectionListItemViewModel vm)
        {
            card.BindViewModel(vm);
        }
    }

    public SectionCard()
    {
        _sectionIconCacheService = App.Services.GetRequiredService<SectionIconCacheService>();

        InitializeComponent();

        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is SectionListItemViewModel vm)
            {
                BindViewModel(vm);
            }
        };
    }

    private void BindViewModel(SectionListItemViewModel vm)
    {
        DisplayNameText.Text = vm.DisplayName;
        SummaryText.Text = vm.Summary;

        if (!string.IsNullOrEmpty(vm.IconPath))
        {
            var imageResource = _sectionIconCacheService.Get(vm.IconPath);
            if (imageResource?.Image is not null)
            {
                SectionIcon.Source = imageResource.Image;
                SectionIconBorder.Visibility = Visibility.Visible;
            }
            else
            {
                SectionIcon.Source = null;
                SectionIconBorder.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            SectionIcon.Source = null;
            SectionIconBorder.Visibility = Visibility.Collapsed;
        }
    }

    private void DeleteSection_Click(object sender, RoutedEventArgs e)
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
            Text = "Delete this section?",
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
            Text = ViewModel?.DisplayName ?? DisplayNameText.Text,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        description.Inlines.Add(new Run
        {
            Text = "? This permanently removes the section, its targets, routing keywords, dimension selections, and icon."
        });

        var confirmButton = new Button
        {
            Content = "Yes, Delete Section",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"]
        };

        confirmButton.Click += (_, _) =>
        {
            confirmationFlyout.Hide();
            var vm = ViewModel ?? DataContext as SectionListItemViewModel;
            vm?.DeleteSection();
        };

        panel.Children.Add(title);
        panel.Children.Add(description);
        panel.Children.Add(confirmButton);

        return panel;
    }
}
