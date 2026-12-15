using CommunityToolkit.Mvvm.ComponentModel;
using WinRT;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.ViewModels.Mods;

public enum ModCardPage { Selection, Browse, Presets }

[GeneratedBindableCustomProperty]
public sealed partial class ModCardViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly Func<ModCardViewModel, Task>? _onToggleRequested;
    private readonly Func<ModCardViewModel, Task>? _onRemoveFromPresetRequested;

    public ResolvedMod Model { get; private set; }

    [ObservableProperty]
    public partial CardTheme? CardTheme { get; set; }

    public ModCardViewModel(
        ResolvedMod model,
        AppRuntimeContext runtime,
        Func<ModCardViewModel, Task>? onToggleRequested = null,
        CardTheme? cardTheme = null,
        bool canToggle = true,
        bool showActivationState = true,
        bool showAddToPresetMenu = true,
        Func<ModCardViewModel, Task>? onRemoveFromPresetRequested = null,
        bool loadPreviewImages = true)
    {
        Model = model;
        _runtime = runtime;
        CardTheme = cardTheme;
        _onToggleRequested = onToggleRequested;
        _onRemoveFromPresetRequested = onRemoveFromPresetRequested;
        CanToggle = canToggle;
        ShowActivationState = showActivationState;
        ShowAddToPresetMenu = showAddToPresetMenu;

        IsEnabled = ShowActivationState && !model.Mod.IsDisabled;
        IsDisabled = !IsEnabled;

        if (loadPreviewImages)
            PreviewImagePaths = _runtime.FindPreviewImages(model.Mod);
    }

    public string ModNameTruncated => Truncate(Model.Mod.ModName, 36);
    public string FolderName => Model.Mod.FolderName;
    public string ModName => Model.Mod.ModName ?? Model.Mod.FolderName;
    public string Author => Model.Mod.Author ?? "Unknown";
    public string? Version => Model.Mod.Version;
    public string FolderPath => Model.Mod.FolderPath;
    public string TargetDisplayName => !string.IsNullOrWhiteSpace(Model.TargetDisplayName) ? Model.TargetDisplayName : "No Target";
    public string CharacterDisplayName => TargetDisplayName;

    public string Namespace => Model.NamespaceRoutingKeyword;
    private bool? PreviewPrimaryNamespace { get; init; }
    public bool IsPrimaryNamespace => PreviewPrimaryNamespace ??
        (!string.IsNullOrWhiteSpace(Namespace) && string.Equals(Namespace,
            _runtime.CurrentGameProfile?.Settings.PrimaryNamespaceRoutingKeyword, StringComparison.OrdinalIgnoreCase));
    public string SectionKey => Model.SectionDefinition?.Key ?? Model.Mod.Target;
    public IReadOnlyList<string> PreviewImagePaths { get; private set; } = [];
    public bool HasPreviews => PreviewImagePaths.Count > 0;
    public bool HasTarget => !string.IsNullOrWhiteSpace(Model.TargetDisplayName);
    public bool HasAuthor => !string.IsNullOrWhiteSpace(Model.Mod.Author) &&
                             !string.Equals(Model.Mod.Author.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);
    public bool HasVersion => !string.IsNullOrWhiteSpace(Model.Mod.Version);

    [ObservableProperty]
    public partial bool IsDisabled { get; private set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; private set; }

    [ObservableProperty]
    public partial ModCardPage CardPage { get; set; }

    [ObservableProperty]
    public partial bool IsPreviewSample { get; set; }

    public bool CanToggle { get; }
    public bool ShowActivationState { get; }
    public bool ShowAddToPresetMenu { get; }
    public bool CanRemoveFromPreset => _onRemoveFromPresetRequested is not null;
    public string NormalizedFolderName => _runtime.GetNormalizedFolderName(Model.Mod);

    public IReadOnlyList<ModPreset> GetAvailablePresets() => _runtime.CurrentPresets;
    public (GameProfile? Profile, IReadOnlyList<ModPreset> Presets) GetPresetMembershipSnapshot() =>
        (_runtime.CurrentGameProfile, _runtime.CurrentPresets);
    public IReadOnlyList<ModPreset> GetContextMenuPresets() => _runtime.GetContextMenuPresets();

    public bool IsInPreset(ModPreset preset)
    {
        string normalized = NormalizedFolderName;
        return preset.ModNormalizedFolderNames.Any(
            x => string.Equals(x, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public void TogglePresetMembership(ModPreset preset)
    {
        string normalized = NormalizedFolderName;
        if (IsInPreset(preset))
            _runtime.RemoveModFromPreset(preset.Id, normalized);
        else
            _runtime.AddModToPreset(preset.Id, normalized);
    }

    public string? GetPresetNameError(string name) => _runtime.GetPresetNameError(name);

    public void CreatePresetWithMod(string presetName)
    {
        _runtime.CreatePreset(presetName, [NormalizedFolderName]);
    }

    public IReadOnlyList<ResolvedMod> GetPresetConflicts(ModPreset preset) =>
        _runtime.FindPresetConflicts(preset.Id, Model);

    public IReadOnlyDictionary<string, ResolvedMod> GetPresetConflictCandidates() =>
        _runtime.FindPresetConflictCandidates(Model);

    public void ReplaceConflictingModsInPreset(ModPreset preset) =>
        _runtime.ReplaceConflictingModsInPreset(preset.Id, Model);

    public Task<(bool Applied, IReadOnlyList<PresetMembershipReplacement> Replacements)> UpdatePresetMembershipsAsync(
        GameProfile? originalProfile,
        IReadOnlyList<ModPreset> originalPresets,
        IReadOnlyList<ModPresetMembershipChange> changes,
        IReadOnlyList<PresetMembershipReplacement> displayedReplacements) =>
        _runtime.UpdatePresetMembershipsAsync(Model, originalProfile, originalPresets, changes, displayedReplacements);

    public async Task RemoveFromPresetAsync()
    {
        if (_onRemoveFromPresetRequested is not null)
        {
            await _onRemoveFromPresetRequested(this);
        }
    }

    public async Task ToggleModStateAsync()
    {
        if (!CanToggle)
            return;

        if (_onToggleRequested is not null)
        {
            await _onToggleRequested(this);
        }
    }

    internal void RefreshModel(ResolvedMod model, bool preserveUnchangedPreviews = false)
    {
        var previous = Model;
        Model = model;
        if (preserveUnchangedPreviews &&
            (previous.Mod.ModName != model.Mod.ModName || previous.Mod.Author != model.Mod.Author ||
             previous.Mod.Version != model.Mod.Version || previous.TargetDisplayName != model.TargetDisplayName ||
             previous.NamespaceRoutingKeyword != model.NamespaceRoutingKeyword))
        {
            OnPropertyChanged(nameof(Model));
        }

        bool refreshPreviews = !preserveUnchangedPreviews || CardPage != ModCardPage.Selection || !model.Mod.IsDisabled;
        RefreshState(manualChange: false, preserveUnchangedPreviews, refreshPreviews);
    }

    // Scoped to the synchronous property notification. Recycled views never inherit a pending fade.
    public bool IsManualActivationChange { get; private set; }

    public void RefreshState(bool manualChange = false) => RefreshState(manualChange, preserveUnchangedPreviews: false);

    private void RefreshState(bool manualChange, bool preserveUnchangedPreviews, bool refreshPreviews = true)
    {
        IsManualActivationChange = manualChange;
        try
        {
            IsEnabled = ShowActivationState && !Model.Mod.IsDisabled;
            IsDisabled = !IsEnabled;
        }
        finally
        {
            IsManualActivationChange = false;
        }
        if (refreshPreviews)
            RefreshPreviewImagePaths(preserveUnchangedPreviews);
    }

    internal void RefreshPreviewImagePaths(bool preserveUnchangedPreviews = false)
    {
        var paths = _runtime.FindPreviewImages(Model.Mod);
        if (!preserveUnchangedPreviews || !PreviewImagePaths.SequenceEqual(paths, StringComparer.Ordinal))
            UpdatePreviewImagePaths(paths);
    }

    public void UpdatePreviewImagePaths(IReadOnlyList<string> paths)
    {
        if (ReferenceEquals(PreviewImagePaths, paths))
            return;

        PreviewImagePaths = paths;
        OnPropertyChanged(nameof(PreviewImagePaths));
    }

    public Task<Result> ReplacePreviewImageAsync(int index, string sourceImagePath) =>
        _runtime.ReplaceModPreviewImageAsync(Model.Mod, index, sourceImagePath);

    public Task<Result> InsertPreviewImageAsync(int insertIndex, string sourceImagePath) =>
        _runtime.InsertModPreviewImageAsync(Model.Mod, insertIndex, sourceImagePath);

    public Task<Result> MovePreviewImageAsync(int previewIndex, int destinationIndex) =>
        _runtime.MoveModPreviewImageAsync(Model.Mod, previewIndex, destinationIndex);

    public Task<Result> DeletePreviewImageAsync(int previewIndex) =>
        _runtime.DeleteModPreviewImageAsync(Model.Mod, previewIndex);

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
            return value;

        var truncated = value[..maxLength];
        var lastSpace = truncated.LastIndexOf(' ');

        if (lastSpace > 0)
            truncated = truncated[..lastSpace];

        return $"{truncated}…";
    }

    public static ModCardViewModel CreatePreviewSample(
        CardTheme? cardTheme = null,
        AppRuntimeContext? runtime = null,
        bool usePrimaryNamespace = true,
        bool isEnabled = true,
        bool showTarget = true,
        bool showAuthor = true,
        bool showVersion = true)
    {
        runtime ??= new AppRuntimeContext();
        var primary = runtime.CurrentGameProfile?.Settings.PrimaryNamespaceRoutingKeyword;
        if (string.IsNullOrWhiteSpace(primary))
            primary = "Character";

        string namespaceName = usePrimaryNamespace ? primary
            : primary.Equals("Misc", StringComparison.OrdinalIgnoreCase) ? "Character" : "Misc";
        var parsedMod = new ParsedMod
        {
            FolderName = "Mod Name",
            ModName = "Mod Name",
            Author = showAuthor ? "Author" : null,
            Version = showVersion ? "v1.0.0" : null,
            NamespaceRoutingKeyword = namespaceName,
            Target = showTarget ? "Target" : string.Empty,
            IsDisabled = !isEnabled
        };

        var resolvedMod = new ResolvedMod(
            parsedMod,
            NamespaceDefinition: null,
            SectionDefinition: null,
            TargetDefinition: null
        );

        return new ModCardViewModel(
            resolvedMod,
            runtime,
            onToggleRequested: null,
            cardTheme: cardTheme,
            canToggle: false,
            showAddToPresetMenu: false,
            loadPreviewImages: false
        )
        {
            IsPreviewSample = true,
            PreviewPrimaryNamespace = usePrimaryNamespace
        };
    }
}
