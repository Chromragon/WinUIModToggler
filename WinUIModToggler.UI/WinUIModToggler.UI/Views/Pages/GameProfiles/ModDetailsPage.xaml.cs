using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Reactive;
using System.Threading.Tasks;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.GameProfiles;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class ModDetailsPage : Page
{
    private readonly AppNavigationService _navigation;
    private string[] _knownNamespaces = [];
    public ModDetailsPageViewModel ViewModel { get; }

    public ModDetailsPage()
    {
        ViewModel = App.Services.GetRequiredService<ModDetailsPageViewModel>();
        _navigation = App.Services.GetRequiredService<AppNavigationService>();

        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not NavigationContext { Mod: { } mod } context)
            return;

        try
        {
            _knownNamespaces = context.KnownModNamespaces;
            ViewModel.Initialize(context.GameProfileId, mod);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private async void ChangeTarget_Click(object sender, RoutedEventArgs e)
    {
        PageError.IsOpen = false;
        try
        {
            var draft = ViewModel.CreateTargetEditor(_knownNamespaces);
            var editor = new ModTargetEditor(draft);
            var dialog = new ContentDialog
            {
                Title = "Change mod target",
                Content = editor,
                PrimaryButtonText = "Save",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                IsPrimaryButtonEnabled = draft.CanSave,
                XamlRoot = XamlRoot
            };

            draft.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(draft.Change))
                    editor.SetSaveError(null);
                if (args.PropertyName == nameof(draft.CanSave))
                    dialog.IsPrimaryButtonEnabled = draft.CanSave;
            };

            dialog.PrimaryButtonClick += async (_, args) =>
            {
                if (draft.Change is not { } change)
                {
                    args.Cancel = true;
                    return;
                }

                var deferral = args.GetDeferral();
                editor.IsEnabled = false;
                try
                {
                    await ViewModel.UpdateTargetAsync(change);
                }
                catch (Exception ex)
                {
                    args.Cancel = true;
                    editor.SetSaveError(ex.Message);
                }
                finally
                {
                    editor.IsEnabled = true;
                    deferral.Complete();
                }
            };

            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void RenameMod_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Mod is { } mod)
        {
            var form = ViewModel.RenameModForm;
            OpenMetadataEditor(form, form.Fields.ModName, mod.Name, RenameModFlyout, ModNameOptionsButton, RenameSaveError);
        }
    }

    private async void RenameModConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (await SettingsFormFlyout.SubmitAsync(ViewModel.RenameModForm, RenameModFlyout, (Button)sender, RenameSaveError)
            && IsLoaded)
        {
            _navigation.UpdatePresentation(AppRoute.ModDetails, item => item.Label = ViewModel.Mod?.Name);
        }
    }

    private void EditAuthor_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Mod is { CanEditAuthor: true } mod)
        {
            var form = ViewModel.EditAuthorForm;
            OpenMetadataEditor(form, form.Fields.Author, mod.ParsedMod.Author,
                EditAuthorFlyout, AuthorOptionsButton, AuthorSaveError);
        }
    }

    private async void EditAuthorConfirm_Click(object sender, RoutedEventArgs e) =>
        await SettingsFormFlyout.SubmitAsync(ViewModel.EditAuthorForm, EditAuthorFlyout, (Button)sender, AuthorSaveError);

    private void EditVersion_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Mod is { } mod)
        {
            var form = ViewModel.EditVersionForm;
            OpenMetadataEditor(form, form.Fields.Version, mod.ParsedMod.Version,
                EditVersionFlyout, VersionOptionsButton, VersionSaveError);
        }
    }

    private async void EditVersionConfirm_Click(object sender, RoutedEventArgs e) =>
        await SettingsFormFlyout.SubmitAsync(ViewModel.EditVersionForm, EditVersionFlyout, (Button)sender, VersionSaveError);

    private static void OpenMetadataEditor<TFields>(
        FormGroup<TFields, Unit> form, FormField<string> field, string? value,
        Flyout flyout, Button anchor, InfoBar error)
        where TFields : class
    {
        field.Value = value ?? string.Empty;
        form.AcceptChanges();
        form.Reset();
        error.IsOpen = false;
        flyout.ShowAt(anchor);
    }

    private async void RemoveAuthor_Click(object sender, RoutedEventArgs e) =>
        await RemoveMetadataAsync(() => ViewModel.UpdateAuthorAsync(null));

    private async void RemoveVersion_Click(object sender, RoutedEventArgs e) =>
        await RemoveMetadataAsync(() => ViewModel.UpdateVersionAsync(null));

    private async Task RemoveMetadataAsync(Func<Task> remove)
    {
        PageError.IsOpen = false;
        try
        {
            await remove();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Mod is not { } mod)
            return;

        PageError.IsOpen = false;
        try
        {
            ExplorerLauncher.OpenFolder(mod.FolderPath);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void ShowError(string message)
    {
        PageError.Message = message;
        PageError.IsOpen = true;
    }
}
