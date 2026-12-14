using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModDetailsPageViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan KeybindsRevealDelay = TimeSpan.FromMilliseconds(350);

    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;
    private readonly SemaphoreSlim _editLock = new(1, 1);
    private readonly SerialDisposable _loadSubscription = new();
    private string _profileId = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModFolderLabel))]
    public partial ModListItemViewModel? Mod { get; private set; }

    public string ModFolderLabel
    {
        get
        {
            const int maxLength = 38;
            const int prefixLength = 14;
            const int suffixLength = maxLength - prefixLength - 1;
            string name = Mod?.FolderName ?? string.Empty;
            if (name.Length <= maxLength)
                return name;

            int[] characters = StringInfo.ParseCombiningCharacters(name);
            return characters.Length <= maxLength
                ? name
                : name[..characters[prefixLength]] + "…" + name[characters[^suffixLength]..];
        }
    }

    [ObservableProperty]
    public partial bool ShowKeybinds { get; private set; }

    public FormGroup<RenameModFields, Unit> RenameModForm { get; }
    public FormGroup<EditAuthorFields, Unit> EditAuthorForm { get; }
    public FormGroup<EditVersionFields, Unit> EditVersionForm { get; }
    public ModLinksViewModel ModLinks { get; }
    public ModKeybindsViewModel Keybinds { get; }

    public ModDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;
        ModLinks = new ModLinksViewModel(runtime, _editLock);
        Keybinds = new ModKeybindsViewModel(runtime, _editLock, () =>
            (_profileId, Mod?.FolderPath ?? throw new InvalidOperationException("No mod is open.")));

        var renameFields = new RenameModFields
        {
            ModName = new FormField<string>(
                string.Empty,
                Validators.Required("Mod name cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Mod name cannot start or end with spaces."),
                Validators.ValidFolderNamePart("Mod name contains characters that cannot be used in folder names."))
        };

        RenameModForm = FormGroup
            .Create(renameFields)
            .OnSubmit(fields => RenameAsync(fields.ModName.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var authorFields = new EditAuthorFields
        {
            Author = new FormField<string>(
                string.Empty,
                Validators.Required("Author cannot be blank."),
                Validators.NoLeadingOrTrailingSpaces("Author cannot start or end with spaces."),
                Validators.ValidFolderNamePart("Author contains characters that cannot be used in folder names."))
        };

        EditAuthorForm = FormGroup
            .Create(authorFields)
            .OnSubmit(fields => UpdateAuthorAsync(fields.Author.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();

        var versionFields = new EditVersionFields
        {
            Version = new FormField<string>(
                string.Empty,
                Validators.Version("Use digits separated by dots, like 1.2."),
                Validators.ValidFileName("Version must end with a digit."))
        };

        EditVersionForm = FormGroup
            .Create(versionFields)
            .OnSubmit(fields => UpdateVersionAsync(fields.Version.Value))
            .AcceptChangesOnSubmit()
            .ResetOnSubmit()
            .Build();
    }

    public void Initialize(string profileId, ModListItemViewModel mod)
    {
        if (_loadSubscription.IsDisposed)
            return;

        _loadSubscription.Disposable = Disposable.Empty;
        ShowKeybinds = false;
        _profileId = profileId;
        Mod = mod;

        var firstBatch = Observable.FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                handler => Keybinds.PropertyChanged += handler,
                handler => Keybinds.PropertyChanged -= handler)
            .Where(change => change.EventArgs.PropertyName == nameof(ModKeybindsViewModel.HasActions) && Keybinds.HasActions)
            .Take(1);

        _loadSubscription.Disposable = new CompositeDisposable(
            // Fast scans can otherwise start the section entrance during page navigation.
            firstBatch.Zip(Observable.Timer(KeybindsRevealDelay), (_, _) => true)
                .ObserveOnUI(_uiScheduler)
                .Subscribe(show => ShowKeybinds = show),
            Observable.FromAsync(cancellationToken => ModLinks.LoadAsync(mod.FolderPath, cancellationToken))
                .Subscribe(_ => { }, error => Debug.WriteLine($"Could not load mod links: {error.Message}")),
            Observable.FromAsync(Keybinds.LoadAsync)
                .Subscribe(_ => { }, error => Debug.WriteLine($"Could not load mod keybinds: {error.Message}")));
    }

    public void Dispose() => _loadSubscription.Dispose();

    public Task RenameAsync(string name) =>
        UpdateMetadataAsync(mod => (name, mod.Author, mod.Version));

    public Task UpdateAuthorAsync(string? author) =>
        UpdateMetadataAsync(mod => (mod.ModName, author, mod.Version));

    public Task UpdateVersionAsync(string? version) =>
        UpdateMetadataAsync(mod => (mod.ModName, mod.Author, version));

    public ModTargetEditorViewModel CreateTargetEditor(IEnumerable<string> knownNamespaces)
    {
        var mod = Mod ?? throw new InvalidOperationException("No mod is open.");
        return new ModTargetEditorViewModel(_runtime.GetGameProfile(_profileId), mod.Resolved, knownNamespaces, UpdateTargetAsync);
    }

    private Task UpdateTargetAsync(ModTargetChange change) => UpdateModAsync(async mod =>
    {
        var resolved = await _runtime.UpdateModTargetAsync(_profileId, mod.FolderPath, change);
        string? iconPath = resolved is { NamespaceDefinition: { } ns, SectionDefinition: { } section }
            ? GameProfileAssets.GetSectionIconPath(ns.NamespaceFolderPath, section.Key)
            : null;
        return new ModListItemViewModel(resolved, iconPath);
    });

    private Task UpdateMetadataAsync(Func<ParsedMod, (string Name, string? Author, string? Version)> edit) =>
        UpdateModAsync(async mod =>
        {
            var (name, author, version) = edit(mod.ParsedMod);
            var updated = await _runtime.UpdateModMetadataAsync(_profileId, mod.FolderPath, name, author, version);
            return mod with { Resolved = mod.Resolved with { Mod = updated } };
        });

    private async Task UpdateModAsync(Func<ModListItemViewModel, Task<ModListItemViewModel>> edit)
    {
        await _editLock.WaitAsync();
        try
        {
            var mod = Mod ?? throw new InvalidOperationException("No mod is open.");
            var updated = await edit(mod);
            ModLinks.UpdateFolderPath(updated.FolderPath);
            Mod = updated;
        }
        finally
        {
            _editLock.Release();
        }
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
