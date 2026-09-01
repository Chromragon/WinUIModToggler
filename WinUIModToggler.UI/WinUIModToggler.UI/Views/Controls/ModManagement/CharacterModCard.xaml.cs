using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.ModManagement;

namespace WinUIModToggler.UI.Views.Controls.ModManagement;

public sealed partial class CharacterModCard : SettingsCard
{
    private readonly CharacterIconService _characterIconService;

    public CharacterModCard()
    {
        _characterIconService =
            App.Services.GetRequiredService<CharacterIconService>();

        InitializeComponent();
    }

    public void UpdateProperties(CharacterModListItemViewModel viewModel, uint phase)
    {
        switch (phase)
        {
            case 0:
                // Phase 0: Reset recycled UI state before new data is applied.
                // Hide the previous portrait immediately to prevent visual ghosts,
                // but keep the existing Source to avoid unnecessary image churn.
                ModName.Text = string.Empty;
                ModDescription.Text = string.Empty;
                CharacterIcon.Visibility = Visibility.Collapsed;
                break;

            case 1:
                // Phase 1: Apply lightweight textual content.
                ModName.Text = viewModel.ModName;
                ModDescription.Text = viewModel.Description;
                break;

            case 2:
                // Phase 2: Attach the cached portrait.
                // This only swaps an existing BitmapImage reference—no disk I/O or
                // decoding occurs here. Reveal the image once WinUI reports it is ready.
                var imageResource = _characterIconService.Get(viewModel.IconPath);

                if (imageResource is not null)
                {
                    CharacterIcon.Source = imageResource.Image;

                    imageResource.InvokeWhenLoaded(() =>
                    {
                        CharacterIcon.Visibility = Visibility.Visible;
                    });
                }
                break;
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is CharacterModListItemViewModel vm)
        {
            ExplorerLauncher.OpenFolder(vm.FolderPath);
        }
    }

    private void Reresolve_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is CharacterModListItemViewModel vm)
        {
            //vm.Reresolve();
        }
    }
}