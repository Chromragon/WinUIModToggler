using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModActivation
{
    public static void ToggleMod(Mod mod, GameProfileSettings config)
    {
        string disabledPrefix = config.DisabledFolderPrefix;
        string? parentFolder = Path.GetDirectoryName(mod.FolderPath);
        if (parentFolder is null) return;

        // 1. Check reality: Does the actual folder name currently start with the prefix?
        string currentActualName = Path.GetFileName(mod.FolderPath);
        bool isActuallyDisabled = currentActualName.StartsWith(disabledPrefix, StringComparison.OrdinalIgnoreCase);

        // 2. Determine the target folder name based on reality, not just memory state
        string newFolderName;
        if (isActuallyDisabled)
        {
            // It's already disabled on disk, so our target is to strip it
            newFolderName = ModFolderParser.StripDisabledPrefix(currentActualName, disabledPrefix);
        }
        else
        {
            // It's clean on disk, so our target is to prepend it
            newFolderName = disabledPrefix + currentActualName;
        }

        string newPath = Path.Combine(parentFolder, newFolderName);

        // 3. Guard against physical conflicts
        if (!Directory.Exists(mod.FolderPath))
        {
            // Source folder vanished or was moved by something else
            return;
        }

        if (Directory.Exists(newPath))
        {
            // Target folder already exists! (e.g., someone manually made it)
            // Abort to prevent overwriting or crashing
            return;
        }

        // 4. Perform the physical move
        Directory.Move(mod.FolderPath, newPath);

        // 5. Update the memory model to match the new reality
        mod.FolderName = newFolderName;
        mod.FolderPath = newPath;
        mod.IsDisabled = !isActuallyDisabled; // Sync back correctly

        //mod.PreviewImagePaths.Clear();
        //mod.PreviewImagePaths.AddRange(ModPreviewImages.FindPreviewImages(newPath));
    }
}
