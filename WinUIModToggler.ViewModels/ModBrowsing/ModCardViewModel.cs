using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

public sealed partial class ModCardViewModel : ObservableObject
{
    private readonly CharacterResolvedMod _model;
    private readonly AppRuntimeContext _runtime;

    public ModCardViewModel(
        CharacterResolvedMod model,
        AppRuntimeContext runtime)
    {
        _model = model;
        _runtime = runtime;

        IsDisabled = model.Mod.IsDisabled;

        PreviewImagePaths = _runtime.FindPreviewImages(_model.Mod);
    }

    public string FolderName => _model.Mod.FolderName;
    public string ModName => _model.Mod.ModName ?? _model.Mod.FolderName;
    public string Author => _model.Mod.Author ?? "Unknown";
    public string? Version => _model.Mod.Version;
    public string FolderPath => _model.Mod.FolderPath;
    public string CharacterDisplayName => _model.TargetInfo.Character.DisplayName;
    public string OutfitVariant => _model.TargetInfo.OutfitVariant.DisplayName;
    public string CharacterKey => _model.TargetInfo.Character.Key;
    public List<string> PreviewImagePaths = [];

    [ObservableProperty]
    public partial bool IsDisabled { get; private set; }

    public async Task ToggleModStateAsync()
    {
        var oldPaths = PreviewImagePaths;

        await _runtime.ToggleModAsync(_model.Mod);
        await Task.Delay(100);

        var newFolderPath = _model.Mod.FolderPath;

        PreviewImagePaths = _runtime.FindPreviewImages(_model.Mod);

        IsDisabled = _model.Mod.IsDisabled;
    }

    public async Task<Result> ReplacePreviewImageAsync(
    int index,
    string sourceImagePath)
    {
        var result = await _runtime.ReplaceModPreviewImageAsync(
            _model.Mod,
            index,
            sourceImagePath);

        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(_model.Mod);
            //_previewImageService.Invalidate(PreviewImagePaths[index]);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }

        return result;
    }

    public async Task<Result> InsertPreviewImageAsync(
        int insertIndex,
        string sourceImagePath)
    {
        var result = await _runtime.InsertModPreviewImageAsync(
            _model.Mod,
            insertIndex,
            sourceImagePath);

        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(_model.Mod);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }

        return result;
    }

    public async Task<Result> DeletePreviewImageAsync(int previewIndex)
    {
        var result = await _runtime.DeleteModPreviewImageAsync(
            _model.Mod,
            previewIndex);

        if (result.IsSuccess)
        {
            PreviewImagePaths = _runtime.FindPreviewImages(_model.Mod);
            OnPropertyChanged(nameof(PreviewImagePaths));
        }

        return result;
    }
}