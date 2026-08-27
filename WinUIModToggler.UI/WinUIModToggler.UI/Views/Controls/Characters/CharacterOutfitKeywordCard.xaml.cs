using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using WinUIModToggler.ViewModels.Characters;

namespace WinUIModToggler.UI.Views.Controls.Characters;

public sealed partial class CharacterOutfitKeywordCard : SettingsCard
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(OutfitKeywordViewModel),
            typeof(CharacterOutfitKeywordCard),
            new PropertyMetadata(null, OnViewModelChanged));

    public OutfitKeywordViewModel? ViewModel
    {
        get => (OutfitKeywordViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public CharacterOutfitKeywordCard()
    {
        this.InitializeComponent();
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var self = (CharacterOutfitKeywordCard)d;
        self.DataContext = e.NewValue;
    }

    private void EditFlyout_Opened(object sender, object e)
    {
        ViewModel?.EditKeywordForm.Reset();
    }

    private async void RenameKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        EditFlyout.Hide();
        if (ViewModel != null)
        {
            await ViewModel.EditKeywordForm.SubmitAsync();
        }
    }

    private void RemoveKeywordConfirm_Click(object sender, RoutedEventArgs e)
    {
        DeleteConfirmationFlyout.Hide();
        ViewModel?.Remove();
    }
}