using CommunityToolkit.Mvvm.ComponentModel;
using WinRT;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.ViewModels.Mods;

[GeneratedBindableCustomProperty]
public sealed partial class ModCardViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private readonly Func<ModCardViewModel, Task>? _onToggleRequested;

    public ResolvedMod Model { get; }

    [ObservableProperty]
    public partial CardStyle CardStyle { get; set; }

    [ObservableProperty]
    public partial CardStyle2? CardStyle2 { get; set; }

    public ModCardViewModel(
        ResolvedMod model,
        AppRuntimeContext runtime,
        CardStyle cardStyle,
        Func<ModCardViewModel, Task>? onToggleRequested = null,
        CardStyle2? cardStyle2 = null)
    {
        Model = model;
        _runtime = runtime;
        CardStyle = cardStyle;
        CardStyle2 = cardStyle2;
        _onToggleRequested = onToggleRequested;

        IsDisabled = model.Mod.IsDisabled;
        IsEnabled = !model.Mod.IsDisabled;

        PreviewImagePaths = _runtime.FindPreviewImages(model.Mod);
        ModNameTruncated = Truncate(model.Mod.ModName, 36);

        HasTarget = !string.IsNullOrWhiteSpace(model.TargetDisplayName);
        HasAuthor = !string.IsNullOrWhiteSpace(model.Mod.Author) &&
                    !string.Equals(model.Mod.Author.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);
        HasVersion = !string.IsNullOrWhiteSpace(model.Mod.Version);
    }

    public string ModNameTruncated { get; }
    public string FolderName => Model.Mod.FolderName;
    public string ModName => Model.Mod.ModName ?? Model.Mod.FolderName;
    public string Author => Model.Mod.Author ?? "Unknown";
    public string? Version => Model.Mod.Version;
    public string FolderPath => Model.Mod.FolderPath;
    public string TargetDisplayName => !string.IsNullOrWhiteSpace(Model.TargetDisplayName) ? Model.TargetDisplayName : "No Target";
    public string CharacterDisplayName => TargetDisplayName;

    public string Namespace => Model.NamespaceRoutingKeyword;
    public string SectionKey => Model.SectionDefinition?.Key ?? Model.Mod.Target;
    public List<string> PreviewImagePaths { get; set; } = [];
    public bool HasPreviews => PreviewImagePaths.Count > 0;
    public bool HasTarget { get; }
    public bool HasAuthor { get; }
    public bool HasVersion { get; }

    [ObservableProperty]
    public partial bool IsDisabled { get; private set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; private set; }

    [ObservableProperty]
    public partial bool IsInBrowsePage { get; set; }

    [ObservableProperty]
    public partial bool IsPreviewSample { get; set; }

    public async Task ToggleModStateAsync()
    {
        if (_onToggleRequested is not null)
        {
            await _onToggleRequested(this);
        }
    }

    public void RefreshState()
    {
        IsDisabled = Model.Mod.IsDisabled;
        IsEnabled = !Model.Mod.IsDisabled;
        PreviewImagePaths = _runtime.FindPreviewImages(Model.Mod);

        OnPropertyChanged(nameof(PreviewImagePaths));
    }

    public async Task<Result> ReplacePreviewImageAsync(int index, string sourceImagePath)
    {
        var result = await _runtime.ReplaceModPreviewImageAsync(Model.Mod, index, sourceImagePath);
        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(Model.Mod);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }
        return result;
    }

    public async Task<Result> InsertPreviewImageAsync(int insertIndex, string sourceImagePath)
    {
        var result = await _runtime.InsertModPreviewImageAsync(Model.Mod, insertIndex, sourceImagePath);
        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(Model.Mod);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }
        return result;
    }

    public async Task<Result> DeletePreviewImageAsync(int previewIndex)
    {
        var result = await _runtime.DeleteModPreviewImageAsync(Model.Mod, previewIndex);
        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(Model.Mod);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }
        return result;
    }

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

    public static ModCardViewModel CreatePreviewSample(CardStyle2? cardStyle2 = null, AppRuntimeContext? runtime = null)
    {
        runtime ??= new AppRuntimeContext();
        var parsedMod = new ParsedMod
        {
            FolderName = "Mod Name",
            ModName = "Mod Name",
            Author = "Author",
            Version = "v1.0.0",
            NamespaceRoutingKeyword = "Character",
            Target = "Target",
            IsDisabled = false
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
            cardStyle: CardStyle.CreateEmpty(),
            onToggleRequested: null,
            cardStyle2: cardStyle2
        )
        {
            IsPreviewSample = true
        };
    }
}
