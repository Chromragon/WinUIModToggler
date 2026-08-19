using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.ModManagement;

public partial class CharacterModDetailsPageViewModel : ObservableObject
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🧭 Navigation Context
    // ==========================================
    public string GameProfileId { get; private set; } = default!;

    public string FolderPath { get; private set; } = default!;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();

    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    [ObservableProperty]
    public partial LoadingState LoadingState { get; set; } = LoadingState.Loading;
    
    [ObservableProperty]
    public partial bool HasAuthor { get; set; }

    [ObservableProperty]
    public partial bool HasVersion { get; set; }

    // ==========================================
    // 📋 General
    // ==========================================
    [ObservableProperty]
    public partial string ModName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Author { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Version { get; set; } = string.Empty;

    // ==========================================
    // 🧪 Validation & Form Infrastructure
    // ==========================================
    public FormGroup<RenameModFields, Unit> RenameModForm { get; private set; }

    public FormGroup<EditAuthorFields, Unit> EditAuthorForm { get; private set; }

    public FormGroup<EditVersionFields, Unit> EditVersionForm { get; private set; }

    // ==========================================
    // 🎯 Target
    // ==========================================
    [ObservableProperty]
    public partial string? TargetCharacterIconPath { get; set; }

    [ObservableProperty]
    public partial string TargetDisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TargetNamespace { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CharacterName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OutfitVariantName { get; set; } = string.Empty;

    // ==========================================
    // 🔗 Links
    // ==========================================
    [ObservableProperty]
    public partial ModLinksViewModel ModLinks { get; private set; }

    //
    private Mod _mod = default!;

    // ==========================================
    // 🔍 UI Data Queries
    // ==========================================
    private IEnumerable<string> GetExistingLinkDisplayNames()
    {
        return ModLinks.Links
            .Select(x => x.DisplayName);
    }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public CharacterModDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
    }

    public void Initialize(
        string gameProfileId,
        string folderPath)
    {
        GameProfileId = gameProfileId;
        FolderPath = folderPath;

        _runtime.ParsedMods
            .CombineLatest(
                _runtime.AvailableGameProfiles,
                (mods, profiles) => (
                    Mods: mods,
                    Profile: profiles.First(p => p.Settings.ProfileId == GameProfileId)))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(x => RefreshMod(
                x.Mods,
                x.Profile))
            .DisposeWith(_disposables);
    }

    private void RefreshMod(
        IReadOnlyCollection<Mod> mods,
        GameProfile profile)
    {
        var mod = mods.FirstOrDefault(x => x.FolderPath == FolderPath);

        if (mod is null)
        {
            LoadingState = LoadingState.Error;
            return;
        }

        _mod = mod;

        var resolved = _runtime.ResolveMod(
            mod,
            profile)!;

        ModName = mod.ModName ?? mod.FolderName;
        Author = mod.Author ?? string.Empty;
        HasAuthor = !string.IsNullOrWhiteSpace(Author);
        Version = mod.Version ?? string.Empty;
        HasVersion = !string.IsNullOrWhiteSpace(Version);

        TargetNamespace = mod.TargetNamespace;
        CharacterName = resolved.TargetInfo.Character.DisplayName;
        OutfitVariantName = resolved.TargetInfo.OutfitVariant.DisplayName;

        TargetDisplayName =
            $"{OutfitVariantName} ({CharacterName})";

        TargetCharacterIconPath = _runtime.GetCharacterIconPath(GameProfileId, resolved.TargetInfo.Character.Key);

        RefreshLinks(mod);

        var renameFields = new RenameModFields
        {
            ModName = new FormField<string>(
                ModName,
                Validators.Required("Mod name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Mod name cannot start or end with spaces."),
                Validators.ValidFolderNamePart(
                    "Mod name contains characters that cannot be used in folder names."))
        };

        RenameModForm = FormGroup
            .Create(renameFields)
            .OnSubmit(f => RenameMod(f.ModName.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var authorFields = new EditAuthorFields
        {
            Author = new FormField<string>(
                Author,
                Validators.Required("Author cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces(
                    "Author cannot start or end with spaces."),
                Validators.ValidFolderNamePart(
                    "Author contains characters that cannot be used in folder names."))
        };

        EditAuthorForm = FormGroup
            .Create(authorFields)
            .OnSubmit(f => UpdateAuthor(f.Author.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var versionFields = new EditVersionFields
        {
            Version = new FormField<string>(
                Version,
                Validators.Version())
        };

        EditVersionForm = FormGroup
            .Create(versionFields)
            .OnSubmit(f => UpdateVersion(f.Version.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        LoadingState = LoadingState.Success;
    }

    // ==========================================
    // 🔗 Link ViewModel Projection
    // ==========================================
    private void RefreshLinks(Mod mod)
    {
        ModLinks = new ModLinksViewModel(
            addLink: AddLink,
            getExistingDisplayNames: GetExistingLinkDisplayNames);

        foreach (var shortcut in _runtime.FindLinks(mod.FolderPath))
        {
            ModLinks.Links.Add(
                new ModLinkViewModel(
                    shortcutPath: shortcut.ShortcutPath,
                    url: shortcut.Url,
                    displayName: shortcut.DisplayName,
                    update: (shortcutPath, displayName, url) =>
                        UpdateLink(shortcutPath, displayName, url),
                    delete: (linkVm) =>
                        DeleteLink(linkVm),
                    getExistingDisplayNames: GetExistingLinkDisplayNames));
        }
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public async Task RenameMod(string newModName)
    {
        FolderPath = await _runtime.RenameModAsync(_mod, newModName);
        
        _mod.FolderPath = FolderPath;
        _mod.ModName = newModName;

        ModName = newModName;
    }

    public async Task UpdateAuthor(string author)
    {
        FolderPath = await _runtime.UpdateModAuthorAsync(
            _mod,
            string.IsNullOrWhiteSpace(author) ? null : author);

        _mod.FolderPath = FolderPath;
        _mod.Author = string.IsNullOrWhiteSpace(author) ? null : author;

        Author = _mod.Author ?? string.Empty;
        HasAuthor = !string.IsNullOrWhiteSpace(Author);

        EditAuthorForm.Fields.Author.Value = Author;
        EditAuthorForm.Fields.Author.SetInitialValue();
    }

    public async Task UpdateVersion(string version)
    {
        version = version.TrimEnd('.');
        
        FolderPath = await _runtime.UpdateModVersionAsync(
            _mod,
            string.IsNullOrWhiteSpace(version) ? null : version);

        _mod.FolderPath = FolderPath;
        _mod.Version = string.IsNullOrWhiteSpace(version) ? null : version;

        Version = _mod.Version ?? string.Empty;
        HasVersion = !string.IsNullOrWhiteSpace(Version);

        EditVersionForm.Fields.Version.Value = Version;
        EditVersionForm.Fields.Version.SetInitialValue();
    }

    public async Task RemoveVersion()
    {
        await UpdateVersion(string.Empty);
    }

    // ==========================================
    // 🔗 Link Actions
    // ==========================================
    private async Task AddLink(
        string displayName,
        string url)
    {   
        var link = await _runtime.AddModLinkAsync(
            _mod,
            displayName,
            url);

        ModLinks.Links.Add(
            new ModLinkViewModel(
                shortcutPath: link.ShortcutPath,
                url: link.Url,
                displayName: link.DisplayName,
                update: (shortcutPath, newDisplayName, newUrl) =>
                    UpdateLink(shortcutPath, newDisplayName, newUrl),
                delete: (linkVm) =>
                    DeleteLink(linkVm),
                getExistingDisplayNames: GetExistingLinkDisplayNames
            ));
    }

    private async Task UpdateLink(
        string shortcutPath,
        string displayName,
        string url)
    {
        var updated = await _runtime.UpdateModLinkAsync(
            shortcutPath,
            displayName,
            url);

        var vm = ModLinks.Links.First(x => x.ShortcutPath == shortcutPath);

        vm.ShortcutPath = updated.ShortcutPath;
        vm.DisplayName = updated.DisplayName;
        vm.Url = updated.Url;
    }

    private async Task DeleteLink(ModLinkViewModel linkVm)
    {
        await _runtime.DeleteModLinkAsync(linkVm.ShortcutPath);
        ModLinks.Links.Remove(linkVm);
    }
}

public sealed class RenameModFields
{
    public required FormField<string> ModName { get; init; }
}

public sealed class EditAuthorFields
{
    public required FormField<string> Author { get; init; }
}

public sealed class EditVersionFields
{
    public required FormField<string> Version { get; init; }
}