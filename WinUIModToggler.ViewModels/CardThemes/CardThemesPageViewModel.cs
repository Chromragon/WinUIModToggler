using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.CardThemes;

public sealed class CreateCardThemeFields
{
    public required FormField<string> DisplayName { get; init; }
    public required FormField<string> BaseThemeId { get; init; }
}

public sealed partial class CardThemesPageViewModel : ObservableObject, IDisposable
{
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;
    private readonly CompositeDisposable _disposables = new();

    [ObservableProperty]
    public partial LoadingState LoadingState { get; private set; } = LoadingState.Loading;

    private readonly ObservableCollection<CardThemeListItemViewModel> _allCardThemes = [];
    public AdvancedCollectionView CardThemes { get; }
    public AdvancedCollectionView BaseThemes { get; }

    public FormGroup<CreateCardThemeFields, CardThemeListItemViewModel> CreateCardThemeForm { get; }

    public CardThemesPageViewModel(
        AppRuntimeContext runtime,
        IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        CardThemes = new AdvancedCollectionView(_allCardThemes)
        {
            Filter = item => item is CardThemeListItemViewModel { IsBuiltIn: false }
        };
        BaseThemes = new AdvancedCollectionView(_allCardThemes);
        var sortByName = new SortDescription<CardThemeListItemViewModel>(
            nameof(CardThemeListItemViewModel.DisplayName), SortDirection.Ascending);
        CardThemes.SortDescriptions.Add(sortByName);
        BaseThemes.SortDescriptions.Add(sortByName);

        var fields = new CreateCardThemeFields
        {
            DisplayName = new FormField<string>(
                string.Empty,
                Validators.Required("Theme name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Theme name cannot start or end with spaces."),
                Validators.Unique(
                    () => _allCardThemes.Select(t => t.DisplayName),
                    "A card theme with this name already exists.")),
            BaseThemeId = new FormField<string>(string.Empty, Validators.Required("Choose a base theme."))
        };

        CreateCardThemeForm = FormGroup
            .Create(fields)
            .OnSubmit(f => Task.FromResult(CreateCardTheme(f.DisplayName.Value, f.BaseThemeId.Value)))
            .ResetOnSubmit()
            .Build();

        _runtime.CardThemes
            .ObserveOnUI(_uiScheduler)
            .Subscribe(ProjectCardThemes)
            .DisposeWith(_disposables);
    }

    public void Dispose() => _disposables.Dispose();

    private void ProjectCardThemes(List<CardTheme> themes)
    {
        for (int i = _allCardThemes.Count - 1; i >= 0; i--)
        {
            if (!themes.Any(t => string.Equals(t.Id, _allCardThemes[i].ThemeId, StringComparison.OrdinalIgnoreCase)))
            {
                _allCardThemes.RemoveAt(i);
            }
        }

        foreach (var theme in themes)
        {
            var existing = _allCardThemes.FirstOrDefault(
                t => string.Equals(t.ThemeId, theme.Id, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                existing.SyncFromDomain(theme.DisplayName);
                continue;
            }

            _allCardThemes.Add(CreateItemViewModel(theme));
        }

        LoadingState = LoadingState.Success;
    }

    private CardThemeListItemViewModel CreateItemViewModel(CardTheme theme) => new(
        theme.Id,
        theme.DisplayName,
        theme.FolderPath,
        theme.IsBuiltIn,
        RenameCardTheme,
        DuplicateCardTheme,
        DeleteCardTheme,
        ExportCardThemeAsync,
        () => _allCardThemes.Select(t => t.DisplayName));

    public CardThemeListItemViewModel? GetPreferredBaseTheme()
    {
        string themeId = _runtime.GetCurrentCardTheme().Id;
        return _allCardThemes.FirstOrDefault(theme => string.Equals(theme.ThemeId, themeId, StringComparison.OrdinalIgnoreCase));
    }

    private CardThemeListItemViewModel CreateCardTheme(string displayName, string baseThemeId)
    {
        var theme = _runtime.DuplicateCardTheme(baseThemeId, displayName);

        return _allCardThemes.FirstOrDefault(
                t => string.Equals(t.ThemeId, theme.Id, StringComparison.OrdinalIgnoreCase))
            ?? CreateItemViewModel(theme);
    }

    public void RenameCardTheme(string themeId, string newDisplayName)
    {
        _runtime.RenameCardTheme(themeId, newDisplayName);
    }

    public void DeleteCardTheme(string themeId)
    {
        _runtime.DeleteCardTheme(themeId);
    }

    public void DuplicateCardTheme(string sourceThemeId, string newDisplayName)
    {
        _runtime.DuplicateCardTheme(sourceThemeId, newDisplayName);
    }

    public Task ExportCardThemeAsync(string themeId, string destinationFilePath)
    {
        return _runtime.ExportCardThemeAsync(themeId, destinationFilePath);
    }

    public Task<CardTheme> ImportCardThemeAsync(string packageFilePath)
    {
        return _runtime.ImportCardThemeAsync(packageFilePath);
    }
}
