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
        ApplyChanges(config, isActuallyDisabled ? [] : [mod], isActuallyDisabled ? [mod] : []);
    }

    internal static HashSet<ParsedMod> ApplyChanges(
        GameProfileSettings config,
        IReadOnlyList<ParsedMod> outgoing,
        IReadOnlyList<ParsedMod> incoming)
    {
        var changed = new HashSet<ParsedMod>();
        if (outgoing.Count == 0 && incoming.Count == 0)
            return changed;

        var savedPaths = ModToggleSnapshots.Save(config, outgoing);
        var enabled = new List<ParsedMod>();
        try
        {
            foreach (var mod in outgoing)
            {
                if (SetModEnabled(mod, config, enabled: false))
                    changed.Add(mod);
            }

            foreach (var mod in incoming)
            {
                if (SetModEnabled(mod, config, enabled: true))
                {
                    changed.Add(mod);
                    enabled.Add(mod);
                }
            }
        }
        finally
        {
            var disabledPaths = savedPaths
                .Where(pair => changed.Contains(pair.Key) && pair.Key.IsDisabled)
                .Select(pair => pair.Value)
                .ToArray();
            ModToggleSnapshots.Restore(config, enabled, disabledPaths);
        }

        return changed;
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
