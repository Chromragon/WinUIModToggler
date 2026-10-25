using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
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
}
