using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public Task<IReadOnlyList<string>> FindModKeybindFilesAsync(string folderPath, CancellationToken cancellationToken) =>
        Task.Run(() => ModKeybindFiles.FindIniFiles(folderPath, cancellationToken), cancellationToken);

    public Task<IReadOnlyList<ModKeybind>> ReadModKeybindFileAsync(
        string folderPath, string relativePath, CancellationToken cancellationToken) =>
        Task.Run(() => ModKeybindFiles.ReadIniFile(folderPath, relativePath, cancellationToken), cancellationToken);

    public static string? GetModShortcutError(string value) => ModKeybindFiles.GetShortcutError(value);

    public async Task<IReadOnlyList<ModKeybind>> UpdateModShortcutAsync(
        string profileId, string folderPath, ModKeybind source, int? shortcutIndex, ModShortcutKind kind, string? value)
    {
        await _modOperationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(GetGameProfile(profileId).Settings.ModsFolderPath));
            folderPath = Path.GetFullPath(folderPath);
            if (!string.Equals(Path.GetDirectoryName(folderPath), root, StringComparison.OrdinalIgnoreCase)
                || !Directory.Exists(folderPath))
            {
                throw new IOException("The mod folder is no longer in this profile.");
            }

            return await Task.Run(() => ModKeybindFiles.UpdateShortcut(folderPath, source, shortcutIndex, kind, value))
                .ConfigureAwait(false);
        }
        finally
        {
            _modOperationLock.Release();
        }
    }
}
