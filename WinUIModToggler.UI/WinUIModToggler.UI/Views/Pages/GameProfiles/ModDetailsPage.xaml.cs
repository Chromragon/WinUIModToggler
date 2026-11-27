using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Threading.Tasks;
using Windows.System;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UI.Models.Navigation;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Pages.GameProfiles;

public sealed partial class ModDetailsPage : Page
{
    private readonly AppNavigationService _navigation;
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
        if (e.Parameter is NavigationContext { Mod: { } mod } context)
        {
            try
            {
                ViewModel.Initialize(context.GameProfileId, mod);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }
    }

    private async void EditMetadata_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Mod?.ParsedMod is not { } mod)
            return;

        var name = new TextBox { Header = "Mod name", Text = mod.ModName };
        var author = new TextBox { Header = "Author", Text = mod.Author ?? string.Empty };
        var version = new TextBox { Header = "Version", Text = mod.Version ?? string.Empty, PlaceholderText = "e.g. 1.2" };
        var fields = new StackPanel { Spacing = 12 };
        fields.Children.Add(name);
        if (!string.IsNullOrEmpty(mod.Target))
            fields.Children.Add(author);
        fields.Children.Add(version);

        await ShowEditorAsync("Edit mod details", fields, async () =>
        {
            await ViewModel.UpdateMetadataAsync(name.Text, author.Text, version.Text);
            _navigation.UpdatePresentation(AppRoute.ModDetails, item => item.Label = ViewModel.Mod?.Name);
        });
    }

    private async void AddLink_Click(object sender, RoutedEventArgs e) => await EditLinkAsync(null);

    private async void EditLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ModLinkInfo link })
            await EditLinkAsync(link);
    }

    private Task EditLinkAsync(ModLinkInfo? existing)
    {
        var name = new TextBox { Header = "Name", Text = existing?.DisplayName ?? string.Empty };
        var url = new TextBox { Header = "URL", Text = existing?.Url ?? string.Empty, PlaceholderText = "https://" };
        var fields = new StackPanel { Spacing = 12 };
        fields.Children.Add(name);
        fields.Children.Add(url);

        return ShowEditorAsync(existing is null ? "Add link" : "Edit link", fields,
            () => ViewModel.SaveLinkAsync(existing, name.Text, url.Text));
    }

    private async void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ModLinkInfo link })
            return;

        try
        {
            if (!Uri.TryCreate(link.Url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !await Launcher.LaunchUriAsync(uri))
            {
                ShowError("Couldn't open the link. Check that it points to a web address.");
            }
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private async void RemoveLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ModLinkInfo link })
            return;

        try
        {
            await ViewModel.DeleteLinkAsync(link);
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

        try
        {
            ExplorerLauncher.OpenFolder(mod.FolderPath);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private async Task ShowEditorAsync(string title, StackPanel fields, Func<Task> save)
    {
        var error = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false };
        fields.Children.Add(error);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = fields,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            dialog.IsPrimaryButtonEnabled = false;
            error.IsOpen = false;
            try
            {
                await save();
            }
            catch (Exception ex)
            {
                args.Cancel = true;
                error.Message = ex.Message;
                error.IsOpen = true;
            }
            finally
            {
                dialog.IsPrimaryButtonEnabled = true;
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();
    }

    private void ShowError(string message)
    {
        PageError.Message = message;
        PageError.IsOpen = true;
    }
}
