using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public sealed class ModScanResult
{
    public ObservableCollection<ParsedMod> ParsedMods { get; } = [];
    public ObservableCollection<UnresolvedMod> UnresolvedMods { get; } = [];

    public int TotalFolders => ParsedMods.Count + UnresolvedMods.Count;
}

public static class ModScanner
{
    public static ModScanResult ScanMods(GameProfile gameProfile)
    {
        var result = new ModScanResult();

        string modsFolder = gameProfile.Settings.ModsFolderPath;
        if (!Directory.Exists(modsFolder))
        {
            return result;
        }

        // Directory enumeration can preserve mixed separators from the configured
        // path. Use the same path form as the in-app folder rename.
        foreach (string folderPath in Directory.EnumerateDirectories(Path.GetFullPath(modsFolder)))
        {
            string? folderName = Path.GetFileName(folderPath);
            if (folderName is null)
            {
                continue;
            }

            if (!ModFolderParser.TryParse(
                    folderName,
                    gameProfile.Settings.DisabledFolderPrefix,
                    out ModFolderParseResult parsed))
            {
                result.UnresolvedMods.Add(new UnresolvedMod
                {
                    FolderName = folderName,
                    FolderPath = folderPath,
                    IsDisabled = ModFolderParser.IsDisabled(
                        folderName,
                        gameProfile.Settings.DisabledFolderPrefix)
                });

                continue;
            }

            string namespaceRoutingKeyword =
                string.IsNullOrWhiteSpace(parsed.TargetNamespace)
                    ? gameProfile.Settings.PrimaryNamespaceRoutingKeyword
                    : parsed.TargetNamespace;

            result.ParsedMods.Add(new ParsedMod
            {
                FolderName = parsed.FolderName,
                FolderPath = folderPath,
                IsDisabled = parsed.IsDisabled,

                HasExplicitNamespace = parsed.TargetNamespace.Length > 0,
                NamespaceRoutingKeyword = namespaceRoutingKeyword,
                Target = parsed.Target,

                ModName = parsed.ModName,
                Author = parsed.Author,
                Version = parsed.Version
            });
        }

        Sort(result);

        return result;
    }

    private static void Sort(ModScanResult result)
    {
        var parsed = result.ParsedMods
            .OrderBy(m => m.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Target, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.IsDisabled)
            .ThenBy(m => m.ModName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        result.ParsedMods.Clear();

        foreach (var mod in parsed)
        {
            result.ParsedMods.Add(mod);
        }

        var unresolved = result.UnresolvedMods
            .OrderBy(m => m.FolderName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        result.UnresolvedMods.Clear();

        foreach (var mod in unresolved)
        {
            result.UnresolvedMods.Add(mod);
        }
    }
}
