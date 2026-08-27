using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using WinUIModToggler.UI.Services;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterCard : SettingsCard
{
    private readonly CharacterIconService _characterIconService;

    public CharacterCard()
    {
        _characterIconService =
            App.Services.GetRequiredService<CharacterIconService>();

        InitializeComponent();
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
                var imageResource =
                   _characterIconService.Get(viewModel.IconPath);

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

    private void DeleteCharacter_Click(object sender, RoutedEventArgs e)
    {
        var confirmationFlyout = new Flyout
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
            Content = CreateDeleteConfirmationContent()
        };

        confirmationFlyout.ShowAt(OptionsButton);
    }

    private FrameworkElement CreateDeleteConfirmationContent()
    {
        var panel = new StackPanel
        {
            Spacing = 12,
            Style = (Style)Application.Current.Resources[
                "SettingsFlyoutStackPanelStyle"]
        };

        var title = new TextBlock
        {
            Text = "Delete this character?",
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
            Text = CharacterName.Text,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        description.Inlines.Add(new Run
        {
            Text =
                "? This permanently removes the character, its outfit variants, " +
                "routing keywords, dimension selections, and icon."
        });

        var confirmButton = new Button
        {
            Content = "Yes, Delete Character",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Style = (Style)Application.Current.Resources[
                "AccentButtonStyle"]
        };

        confirmButton.Click += (_, _) =>
        {
            if (DataContext is CharacterListItemViewModel vm)
            {
                vm.DeleteCharacter();
            }
        };

        panel.Children.Add(title);
        panel.Children.Add(description);
        panel.Children.Add(confirmButton);

        return panel;
    }
}