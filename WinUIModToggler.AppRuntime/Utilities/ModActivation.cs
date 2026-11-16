using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModActivation
{
    public static void ToggleMod(ParsedMod mod, GameProfileSettings config)
    {
        string disabledPrefix = config.DisabledFolderPrefix;
        string currentActualName = Path.GetFileName(mod.FolderPath);
        if (string.IsNullOrWhiteSpace(currentActualName))
            return;

        bool isActuallyDisabled = ModFolderParser.IsDisabled(currentActualName, disabledPrefix);
        SetModEnabled(mod, config, enabled: isActuallyDisabled);
    }

    public static bool SetModEnabled(ParsedMod mod, GameProfileSettings config, bool enabled)
    {
        string disabledPrefix = config.DisabledFolderPrefix;
        string? parentFolder = Path.GetDirectoryName(mod.FolderPath);
        if (parentFolder is null)
            return false;

        string currentActualName = Path.GetFileName(mod.FolderPath);
        if (string.IsNullOrWhiteSpace(currentActualName))
            return false;

        bool isActuallyDisabled = ModFolderParser.IsDisabled(currentActualName, disabledPrefix);
        bool isCurrentlyEnabled = !isActuallyDisabled;
        if (isCurrentlyEnabled == enabled)
        {
            mod.FolderName = currentActualName;
            mod.IsDisabled = isActuallyDisabled;
            return false;
        }

        string newFolderName = enabled
            ? ModFolderParser.StripDisabledPrefix(currentActualName, disabledPrefix)
            : disabledPrefix + currentActualName;

        string newPath = Path.Combine(parentFolder, newFolderName);

        if (!Directory.Exists(mod.FolderPath) || Directory.Exists(newPath))
        {
            return false;
        }

        Directory.Move(mod.FolderPath, newPath);

        mod.FolderName = newFolderName;
        mod.FolderPath = newPath;
        mod.IsDisabled = !enabled;
        return true;
    }
}
