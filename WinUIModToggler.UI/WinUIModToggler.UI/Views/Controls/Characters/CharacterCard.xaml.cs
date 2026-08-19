using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using System;
using System.Diagnostics;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterCard : SettingsCard
{
    public CharacterCard()
    {
        this.InitializeComponent();
    }

    public void UpdateProperties(CharacterListItemViewModel viewModel, uint phase)
    {
        switch (phase)
        {
            case 0:
                // Phase 0: Reset recycled UI state before new data is applied.
                // Hide the previous icon immediately to prevent visual ghosts,
                // but keep the existing Source to avoid unnecessary image churn.
                CharacterName.Text = string.Empty;
                CharacterIcon.Visibility = Visibility.Collapsed;
                SwitchPresenter.Value = false;
                break;

            case 1:
                // Phase 1: Apply lightweight textual content.
                // Text renders immediately while heavier visual content continues loading.
                CharacterName.Text = viewModel.DisplayName;
                break;

            case 2:
                // Phase 2: Attach the cached image resource.
                // This only swaps an existing BitmapImage reference — no disk I/O or decoding
                // occurs here. Reveal the image once WinUI reports it is ready.

                // TODO
                //var icon = viewModel.ResolveIcon();

                //if (icon is not null)
                //{
                //    CharacterIcon.Source = icon.Image;

                //    icon.InvokeWhenLoaded(() =>
                //    {
                //        CharacterIcon.Visibility = Visibility.Visible;
                //    });
                //}

                SwitchPresenter.Value = true;
                break;
        }
    }

    private void DeleteCharacter_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.ShowAt(OptionsButton);
    }

    private void ConfirmDeleteCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is CharacterListItemViewModel vm)
        {
            DeleteConfirmationFlyout.Hide();
            vm.DeleteCharacter();
        }
    }
}