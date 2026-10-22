using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels;

namespace WinUIModToggler.UI.Views.Controls.GameProfiles
{
    public sealed partial class GameProfileCard : SettingsCard
    {
        private readonly GameIconCacheService _gameIconCacheService;
        
        public GameProfileCard()
        {
            _gameIconCacheService = App.Services.GetRequiredService<GameIconCacheService>();

            InitializeComponent();
        }

        public void UpdateProperties(GameProfileListItemViewModel viewModel, uint phase)
        {
            switch (phase)
            {
                case 0:
                    // Phase 0: Reset recycled UI state before new data is applied.
                    // Hide the previous icon immediately to prevent visual ghosts,
                    // but keep the existing Source to avoid unnecessary image churn.
                    DisplayName.Text = string.Empty;
                    GameIcon.Visibility = Visibility.Collapsed;
                    break;

                case 1:
                    // Phase 1: Apply lightweight textual content.
                    // Text renders immediately while heavier visual content continues loading.
                    DisplayName.Text = viewModel.DisplayName;
                    break;

                case 2:
                    // Phase 2: Attach the cached image resource.
                    // This only swaps an existing BitmapImage reference — no disk I/O or decoding
                    // occurs here. Reveal the image once WinUI reports it is ready.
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
                    break;
            }
        }
    }
}
