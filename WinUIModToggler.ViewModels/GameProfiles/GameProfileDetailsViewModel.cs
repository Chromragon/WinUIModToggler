using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Reactive;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Extensions;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.ViewModels;

public sealed partial class GameProfileDetailsPageViewModel : ObservableObject
{
    // ==========================================
    // 📥 Injected Runtime Dependencies
    // ==========================================
    private readonly AppRuntimeContext _runtime;
    private readonly IUiScheduler _uiScheduler;

    // ==========================================
    // 🧭 Navigation Context 
    // ==========================================
    public string GameProfileId { get; private set; } = string.Empty;

    // ==========================================
    // ♻️ Subscription Cleanup Pipeline
    // ==========================================
    private readonly CompositeDisposable _disposables = new();
    public void Dispose() => _disposables.Dispose();

    // ==========================================
    // 🎨 Observable UI State Properties
    // ==========================================
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanToggleProfileStatus))]
    public partial bool IsProfileEnabled { get; set; }
    [ObservableProperty] public partial string CurrentDisplayName { get; set; } = "Loading...";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModsFolder), nameof(HasNoModsFolder), nameof(ModsFolderLabel))]
    public partial string CurrentModsFolderPath { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModsFolderUnavailable), nameof(CanToggleProfileStatus))]
    public partial bool CanEnableProfile { get; private set; }

    public bool IsModsFolderUnavailable => !CanEnableProfile;
    public bool CanToggleProfileStatus => IsProfileEnabled || CanEnableProfile;
    public bool HasModsFolder => !string.IsNullOrWhiteSpace(CurrentModsFolderPath);
    public bool HasNoModsFolder => !HasModsFolder;
    public string ModsFolderLabel => HasModsFolder ? ShortenPath(CurrentModsFolderPath) : "No folder selected";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsToggleRetentionUnavailable))]
    public partial string? ToggleConfigPath { get; private set; }

    [ObservableProperty] public partial string ToggleConfigLabel { get; private set; } = "No file found";
    [ObservableProperty] public partial bool RetainModToggles { get; private set; }
    [ObservableProperty] public partial bool CanRetainModToggles { get; private set; }
    public bool IsToggleRetentionUnavailable => ToggleConfigPath is null;

    public FormGroup<EditProfileNameFields, Unit> EditDisplayNameForm { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCardThemeError))]
    public partial string? CardThemeError { get; private set; }

    public bool HasCardThemeError => !string.IsNullOrEmpty(CardThemeError);

    public Selection<StringSelectionOption> LightCardThemeSelection { get; }
    public Selection<StringSelectionOption> DarkCardThemeSelection { get; }
    public Selection<StringSelectionOption> LightColorPresetSelection { get; }
    public Selection<StringSelectionOption> DarkColorPresetSelection { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasColorPresetError))]
    public partial string? ColorPresetError { get; private set; }
    public bool HasColorPresetError => !string.IsNullOrEmpty(ColorPresetError);

    private GameProfile? _profile;
    private bool _syncingCardThemes;
    private bool _syncingColorPresets;
    [ObservableProperty] public partial string? IconPath { get; private set; }

    // ==========================================
    // 🏷️ Namespace Interpretation State
    // ==========================================
    public Selection<StringSelectionOption> PrimaryNamespaceSelection { get; }

    private readonly ObservableCollection<NamespaceListItemViewModel> _allNamespaces = [];
    public AdvancedCollectionView Namespaces { get; }

    public FormGroup<NamespaceKeywordFields, NamespaceListItemViewModel> AddNamespaceForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public GameProfileDetailsPageViewModel(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _uiScheduler = uiScheduler;

        Namespaces = new AdvancedCollectionView(_allNamespaces);
        Namespaces.SortDescriptions.Add(
            new SortDescription<NamespaceListItemViewModel>(
                nameof(NamespaceListItemViewModel.RoutingKeyword),
                SortDirection.Ascending));

        PrimaryNamespaceSelection = new Selection<StringSelectionOption>(OnPrimaryNamespaceSelectionChanged);
        LightCardThemeSelection = new Selection<StringSelectionOption>(option => SetCardThemeOverride(isLight: true, option));
        DarkCardThemeSelection = new Selection<StringSelectionOption>(option => SetCardThemeOverride(isLight: false, option));
        LightColorPresetSelection = new Selection<StringSelectionOption>(option => SetColorPresetOverride(isLight: true, option));
        DarkColorPresetSelection = new Selection<StringSelectionOption>(option => SetColorPresetOverride(isLight: false, option));

        var nameFields = new EditProfileNameFields
        {
            DisplayName = new FormField<string>(
                string.Empty, value => _runtime.GetGameProfileNameError(GameProfileId, value))
        };
        EditDisplayNameForm = FormGroup.Create(nameFields)
            .OnSubmit(form =>
            {
                _runtime.RenameGameProfile(GameProfileId, form.DisplayName.Value);
                return Task.CompletedTask;
            })
            .Build();

        AddNamespaceForm = FormGroup
            .Create(new NamespaceKeywordFields { RoutingKeyword = CreateNamespaceKeywordField() })
            .OnSubmit(f => Task.FromResult(CreateNamespace(f.RoutingKeyword.Value)))
            .ResetOnSubmit()
            .Build();
    }

    private FormField<string> CreateNamespaceKeywordField(string? currentKeyword = null) =>
        new(
            currentKeyword ?? string.Empty,
            Validators.Required("Routing keyword cannot be blank."),
            Validators.NoLeadingOrTrailingSpaces("Routing keyword cannot start or end with spaces."),
            Validators.ValidRoutingKeyword(
                "Routing keyword contains characters or names that cannot be used in folder names.",
                "Routing keyword cannot contain '[', ']', '(', ')', or '-' (reserved for mod folder naming)."),
            value => _runtime.GetNamespaceKeywordConflict(GameProfileId, value, currentKeyword));

    private NamespaceListItemViewModel CreateNamespaceRow(NamespaceDefinition ns)
    {
        string keyword = ns.RoutingKeyword;
        var renameForm = FormGroup.Create(new RenameNamespaceFields
            {
                RoutingKeyword = CreateNamespaceKeywordField(keyword)
            })
            .OnSubmit(fields => _runtime.RenameNamespaceAsync(GameProfileId, keyword, fields.RoutingKeyword.Value,
                fields.UpdateModReferences.Value))
            .Build();
        return new NamespaceListItemViewModel(keyword, ns.Sections.Count, ns.Dimensions.Count, renameForm, DeleteNamespace);
    }

    public void Initialize(string gameProfileId)
    {
        GameProfileId = gameProfileId;

        _runtime.GameProfileIconChanged
            .Where(change => change.ProfileId == GameProfileId)
            .ObserveOnUI(_uiScheduler)
            .Subscribe(change =>
            {
                if (IconPath == change.IconPath)
                    OnPropertyChanged(nameof(IconPath));
                else
                    IconPath = change.IconPath;
            })
            .DisposeWith(_disposables);

        // Stream pipeline intercepts updates from the central runtime context
        _runtime.GameProfiles
            .Select(profiles => profiles.FirstOrDefault(p => p.Settings.ProfileId == GameProfileId))
            .Where(profile => profile != null)
            .ObserveOnUI(_uiScheduler)
            .Subscribe(profile => ApplyRuntimeState(profile!))
            .DisposeWith(_disposables);

        _runtime.CardThemeSelectionChanged
            .Merge(_runtime.CardThemes.Select(_ => System.Reactive.Unit.Default))
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ => SyncCardThemeSelections())
            .DisposeWith(_disposables);

        _runtime.ColorPresetsChanged
            .ObserveOnUI(_uiScheduler)
            .Subscribe(_ => SyncColorPresetSelections())
            .DisposeWith(_disposables);
    }

    // ==========================================
    // 🔄 Reactive Synchronization Core
    // ==========================================
    private void ApplyRuntimeState(GameProfile profile)
    {
        IconPath = GameProfileAssets.GetGameProfileIconPath(profile.ProfileFolderPath);
        CanEnableProfile = Directory.Exists(profile.Settings.ModsFolderPath);
        IsProfileEnabled = profile.Settings.IsProfileEnabled;
        CurrentDisplayName = profile.Settings.DisplayName;
        CurrentModsFolderPath = profile.Settings.ModsFolderPath;
        _profile = profile;
        RefreshToggleRetention();
        SyncCardThemeSelections();
        SyncColorPresetSelections();

        SyncNamespaces(profile);
    }

    private void SyncCardThemeSelections()
    {
        if (_profile is null)
            return;

        var themes = _runtime.GetCardThemes().Values
            .OrderBy(theme => theme.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(theme => (theme.Id, theme.DisplayName))
            .ToArray();

        _syncingCardThemes = true;
        try
        {
            SyncAppearanceSelection(LightCardThemeSelection, themes, _runtime.GetGlobalCardTheme(true).DisplayName,
                _profile.Settings.GetCardThemeOverride(true));
            SyncAppearanceSelection(DarkCardThemeSelection, themes, _runtime.GetGlobalCardTheme(false).DisplayName,
                _profile.Settings.GetCardThemeOverride(false));
        }
        finally
        {
            _syncingCardThemes = false;
        }
    }

    private void SyncColorPresetSelections()
    {
        if (_profile is not { } profile)
            return;

        _syncingColorPresets = true;
        try
        {
            SyncMode(LightColorPresetSelection, isLight: true);
            SyncMode(DarkColorPresetSelection, isLight: false);
        }
        finally
        {
            _syncingColorPresets = false;
        }

        void SyncMode(Selection<StringSelectionOption> selection, bool isLight)
        {
            var presets = _runtime.GetColorPresets(isLight)
                .OrderBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(preset => (preset.Id, preset.Name)).ToArray();
            SyncAppearanceSelection(selection, presets, _runtime.GetColorPreset(isLight).Name,
                profile.Settings.GetColorPresetOverride(isLight));
        }
    }

    private void SetColorPresetOverride(bool isLight, StringSelectionOption? option)
    {
        if (_syncingColorPresets || _profile is null || option is null)
            return;

        ColorPresetError = null;
        try
        {
            _runtime.SetProfileColorPreset(GameProfileId, isLight, option.Value.Length == 0 ? null : option.Value);
        }
        catch (Exception ex)
        {
            SyncColorPresetSelections();
            ColorPresetError = ex.Message;
        }
    }

    private static void SyncAppearanceSelection(Selection<StringSelectionOption> selection,
        IReadOnlyList<(string Id, string Name)> items, string appSettingName, string? selectedId)
    {
        var options = selection.Options;
        string inheritLabel = $"Use app setting ({appSettingName})";
        if (options.Count == 0 || !options.Skip(1).Select(option => option.Value).SequenceEqual(items.Select(item => item.Id)))
        {
            options.Clear();
            options.Add(new StringSelectionOption(string.Empty, inheritLabel));
            foreach (var item in items)
                options.Add(new StringSelectionOption(item.Id, item.Name));
        }
        else
        {
            options[0].Label = inheritLabel;
            for (int i = 0; i < items.Count; i++)
                options[i + 1].Label = items[i].Name;
        }

        var selected = options.FirstOrDefault(option => string.Equals(option.Value, selectedId, StringComparison.OrdinalIgnoreCase));
        selection.SetSelectedOption(selected ?? options[0]);
    }

    private void SetCardThemeOverride(bool isLight, StringSelectionOption? option)
    {
        if (_syncingCardThemes || _profile is null || option is null)
            return;

        CardThemeError = null;
        try
        {
            _runtime.SetProfileCardTheme(GameProfileId, isLight, option.Value);
        }
        catch (Exception ex)
        {
            SyncCardThemeSelections();
            CardThemeError = ex.Message;
        }
    }

    private void SyncNamespaces(GameProfile profile)
    {
        // Differential update for namespaces list
        for (int i = _allNamespaces.Count - 1; i >= 0; i--)
        {
            if (!profile.Namespaces.Any(n => string.Equals(n.RoutingKeyword, _allNamespaces[i].RoutingKeyword, StringComparison.OrdinalIgnoreCase)))
            {
                _allNamespaces.RemoveAt(i);
            }
        }

        foreach (var ns in profile.Namespaces)
        {
            var existing = _allNamespaces.FirstOrDefault(
                n => string.Equals(n.RoutingKeyword, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                _allNamespaces.Add(CreateNamespaceRow(ns));
            }
            else if (existing.RoutingKeyword != ns.RoutingKeyword ||
                existing.SectionsCount != ns.Sections.Count || existing.DimensionsCount != ns.Dimensions.Count)
            {
                int index = _allNamespaces.IndexOf(existing);
                _allNamespaces[index] = CreateNamespaceRow(ns);
            }
        }

        // Differential update for primary namespace dropdown options
        for (int i = PrimaryNamespaceSelection.Options.Count - 1; i >= 0; i--)
        {
            var opt = PrimaryNamespaceSelection.Options[i];
            if (!profile.Namespaces.Any(n => n.RoutingKeyword == opt.Value))
            {
                PrimaryNamespaceSelection.Options.RemoveAt(i);
            }
        }

        foreach (var ns in profile.Namespaces)
        {
            if (!PrimaryNamespaceSelection.Options.Any(o => string.Equals(o.Value, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase)))
            {
                PrimaryNamespaceSelection.Options.Add(new StringSelectionOption(ns.RoutingKeyword, ns.RoutingKeyword));
            }
        }

        var currentPrimary = profile.Settings.PrimaryNamespaceRoutingKeyword;
        var selectedOpt = PrimaryNamespaceSelection.Options.FirstOrDefault(
            o => string.Equals(o.Value, currentPrimary, StringComparison.OrdinalIgnoreCase));

        if (selectedOpt != PrimaryNamespaceSelection.SelectedOption)
        {
            PrimaryNamespaceSelection.SetSelectedOption(selectedOpt);
        }
    }

    private void OnPrimaryNamespaceSelectionChanged(StringSelectionOption? option)
    {
        if (option is not null && !string.IsNullOrEmpty(GameProfileId))
        {
            _runtime.SetPrimaryNamespace(GameProfileId, option.Value);
        }
    }

    public NamespaceListItemViewModel CreateNamespace(string routingKeyword)
    {
        var cleanedKeyword = routingKeyword.Trim();
        var ns = _runtime.CreateNamespace(GameProfileId, cleanedKeyword);

        var item = _allNamespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, ns.RoutingKeyword, StringComparison.OrdinalIgnoreCase))
            ?? CreateNamespaceRow(ns);

        return item;
    }

    public void DeleteNamespace(string routingKeyword)
    {
        _runtime.DeleteNamespace(GameProfileId, routingKeyword);

        var item = _allNamespaces.FirstOrDefault(
            n => string.Equals(n.RoutingKeyword, routingKeyword, StringComparison.OrdinalIgnoreCase));

        if (item is not null)
        {
            _allNamespaces.Remove(item);
        }
    }

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public void ToggleProfileStatus(bool isEnabled) => _runtime.SetProfileEnabled(GameProfileId, isEnabled);

    public Task UpdateIconAsync(string sourceFilePath) =>
        Task.Run(() => _runtime.SaveGameProfileIcon(GameProfileId, sourceFilePath));

    public void RemoveIcon() => _runtime.DeleteGameProfileIcon(GameProfileId);

    public void ChooseModsFolder(string path) => _runtime.SetModsFolder(GameProfileId, path);

    public void ChooseToggleFile(string path) => _runtime.SetToggleLoaderFile(GameProfileId, path);

    public void SetToggleRetention(bool enabled) =>
        _runtime.SetModToggleSnapshotsEnabled(GameProfileId, enabled);

    public void RefreshToggleRetention()
    {
        var settings = _profile?.Settings;
        string? path = null;
        try
        {
            if (settings is not null)
                path = ModToggleSnapshots.FindStateFile(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // The loader state file can be unavailable while the profile is open.
        }

        CanRetainModToggles = path is not null || settings?.KeepModToggleSnapshots == true;
        ToggleConfigPath = path;
        ToggleConfigLabel = path is null ? "No file found" : ShortenPath(path);
        RetainModToggles = settings?.KeepModToggleSnapshots == true;
    }

    private static string ShortenPath(string path)
    {
        const int maxLength = 38;
        if (path.Length <= maxLength)
            return path;

        string first = path[..14];
        string last = path[^(maxLength - first.Length - 1)..];
        return first + "…" + last;
    }
}

public sealed class EditProfileNameFields
{
    public required FormField<string> DisplayName { get; init; }
}

public sealed class NamespaceKeywordFields
{
    public required FormField<string> RoutingKeyword { get; init; }
}

public sealed class RenameNamespaceFields
{
    public required FormField<string> RoutingKeyword { get; init; }
    public FormField<bool> UpdateModReferences { get; } = new(true);
}
