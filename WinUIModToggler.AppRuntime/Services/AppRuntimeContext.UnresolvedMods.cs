using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public async Task<(IReadOnlyList<UnresolvedMod> Folders, IReadOnlyList<ParsedMod> InferredMods)> ScanUnresolvedModsAsync(
        string profileId, CancellationToken cancellationToken)
    {
        var profile = GetGameProfile(profileId);
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var scan = ModScanner.ScanMods(profile);

            var folders = scan.UnresolvedMods.Concat(ModResolver.FindUnresolvedMods(scan.ParsedMods, profile)
                .Select(item => new UnresolvedMod
                {
                    FolderPath = item.Mod.FolderPath,
                    FolderName = item.Mod.FolderName,
                    IsDisabled = item.Mod.IsDisabled,
                    ParsedMod = item.Mod,
                    Reason = item.Reason
                }))
                .OrderBy(mod => mod.FolderName, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();

            var managedNames = profile.Namespaces.Select(ns => ns.RoutingKeyword).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var inferredMods = scan.ParsedMods
                .Where(mod => mod.HasExplicitNamespace && !managedNames.Contains(mod.NamespaceRoutingKeyword))
                .ToArray();

            return (folders, inferredMods);
        }, cancellationToken);
    }
}
