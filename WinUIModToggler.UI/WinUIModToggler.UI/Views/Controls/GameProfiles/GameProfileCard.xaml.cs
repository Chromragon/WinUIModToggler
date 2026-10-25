using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Windows.Storage.Pickers;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles;

public sealed partial class GameProfileCard : SettingsCard
{
    private readonly GameIconCacheService _gameIconCacheService;

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(GameProfileListItemViewModel),
            typeof(GameProfileCard),
            new PropertyMetadata(null, OnViewModelChanged));

    public GameProfileListItemViewModel? ViewModel
    {
        get => (GameProfileListItemViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GameProfileCard card && e.NewValue is GameProfileListItemViewModel vm)
        {
            card.BindViewModel(vm);
        }
    }

    public GameProfileCard()
    {
        _gameIconCacheService = App.Services.GetRequiredService<GameIconCacheService>();

        InitializeComponent();

        DataContextChanged += (s, e) =>
        {
            if (e.NewValue is GameProfileListItemViewModel vm)
            {
                BindViewModel(vm);
            }
        };
    }

    private void BindViewModel(GameProfileListItemViewModel viewModel)
    {
        DisplayName.Text = viewModel.DisplayName;

        if (string.IsNullOrEmpty(viewModel.IconPath))
        {
            GameIcon.Visibility = Visibility.Collapsed;
            return;
        }

        var imageResource =
           _gameIconCacheService.Get(viewModel.IconPath, GameIconSize.ProfileCard);

        if (imageResource is not null)
        {
            GameIcon.Source = imageResource.Image;

            imageResource.InvokeWhenLoaded(() =>
            {
                GameIcon.Visibility = Visibility.Visible;
            });
        }
        else
        {
            GameIcon.Visibility = Visibility.Collapsed;
        }
    }

    public void UpdateProperties(GameProfileListItemViewModel viewModel, uint phase)
    {
        switch (phase)
        {
            case 0:
                DisplayName.Text = string.Empty;
                GameIcon.Visibility = Visibility.Collapsed;
                break;

            case 1:
                DisplayName.Text = viewModel.DisplayName;
                break;

            case 2:
                if (!string.IsNullOrEmpty(viewModel.IconPath))
                {
                    var imageResource =
                       _gameIconCacheService.Get(viewModel.IconPath, GameIconSize.ProfileCard);

                    if (imageResource is not null)
                    {
                        GameIcon.Source = imageResource.Image;

                        imageResource.InvokeWhenLoaded(() =>
                        {
                            GameIcon.Visibility = Visibility.Visible;
                        });
                    }
                }
                break;
        }
    }

    private async void ExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var vm = ViewModel ?? DataContext as GameProfileListItemViewModel;
        if (vm is null)
        {
            return;
        }

        var savePicker = new FileSavePicker();
        var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hWnd);

        savePicker.SuggestedStartLocation = PickerLocationId.Downloads;
        savePicker.FileTypeChoices.Add(GameProfilePackage.PackageFilterName, [GameProfilePackage.PackageExtension]);
        savePicker.SuggestedFileName = vm.DisplayName;

        var file = await savePicker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }

        await vm.ExportProfileAsync(file.Path);
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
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
            Style = (Style)Application.Current.Resources[
                "SettingsFlyoutStackPanelStyle"]
        };

        var title = new TextBlock
        {
            Text = "Delete this game profile?",
            Style = (Style)Application.Current.Resources[
                "SubtitleTextBlockStyle"]
        };

        var description = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources[
                "BodyTextBlockStyle"]
        };

        description.Inlines.Add(new Run
        {
            Text = "Are you sure you want to delete "
        });

        description.Inlines.Add(new Run
        {
            Text = ViewModel?.DisplayName ?? DisplayName.Text,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        description.Inlines.Add(new Run
        {
            Text =
                "? This permanently removes the game profile, its namespace configurations, and assets."
        });

        var confirmButton = new Button
        {
            Content = "Yes, Delete Profile",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Style = (Style)Application.Current.Resources[
                "AccentButtonStyle"]
        };

        confirmButton.Click += (_, _) =>
        {
            confirmationFlyout.Hide();
            var vm = ViewModel ?? DataContext as GameProfileListItemViewModel;
            if (vm is not null)
            {
                _gameIconCacheService.InvalidateGameProfile(vm.ProfileFolderPath);
                vm.DeleteProfile();
            }
        };

        panel.Children.Add(title);
        panel.Children.Add(description);
        panel.Children.Add(confirmButton);

        return panel;
    }
}
