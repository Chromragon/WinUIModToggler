namespace WinUIModToggler.AppRuntime.Models;

public sealed record ModPreviewChange(
    string ProfileId,
    ParsedMod Mod,
    string FolderPath,
    IReadOnlyList<string> PreviewImagePaths);
