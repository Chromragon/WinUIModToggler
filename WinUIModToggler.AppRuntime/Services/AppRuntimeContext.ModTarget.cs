using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    public Task<ResolvedMod> UpdateModTargetAsync(
        string profileId, string folderPath, ModTargetChange change) =>
        UpdateModFolderAsync(profileId, folderPath, (profile, original) =>
        {
            var (namespaceTag, target) = GetNewRouting(profile, original, change);
            return (original.ModName, original.Author, original.Version, namespaceTag, target);
        }, ValidateNewRouting,
            "This target and mod name cannot be represented together in a mod folder name.");

    public Task<ResolvedMod> ResolveModFolderAsync(
        string profileId, string folderPath, ModTargetChange change, string name, string? author, string? version) =>
        UpdateModFolderAsync(profileId, folderPath, (profile, original) =>
        {
            var (namespaceTag, target) = GetNewRouting(profile, original, change);
            return (name.Trim(),
                string.IsNullOrWhiteSpace(author) ? null : author.Trim(),
                string.IsNullOrWhiteSpace(version) ? null : version.Trim(),
                namespaceTag, target);
        }, ValidateNewRouting, "Check the mod name, author, and version. Use a version such as 1.2.", allowUnparsed: true);

    private static (string NamespaceTag, string Target) GetNewRouting(
        GameProfile profile, ModFolderParseResult original, ModTargetChange change)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        string keyword = change.NamespaceKeyword.Trim();
        var managed = profile.Namespaces.FirstOrDefault(ns => comparer.Equals(ns.RoutingKeyword, keyword));

        if (change is ModTargetChange.Inferred inferred)
        {
            if (managed is not null)
                throw new ArgumentException("This namespace is managed. Select it under Managed.");
            if (keyword.Length == 0)
                throw new ArgumentException("Enter a namespace name.");

            return (keyword, inferred.Target?.Trim() ?? string.Empty);
        }

        if (change is not ModTargetChange.Managed destination)
            throw new ArgumentException("Select a destination for this mod.");

        var section = managed?.Sections.FirstOrDefault(s => comparer.Equals(s.Key, destination.SectionKey));
        var target = section?.Targets.FirstOrDefault(t => comparer.Equals(t.Id, destination.TargetId));
        if (managed is null || section is null || target is null)
            throw new ArgumentException("The selected managed destination is no longer available.");

        string routingKeyword = ModResolver.FindTargetKeyword(profile, managed, section, target, original.Target)
            ?? throw new ArgumentException("The selected target needs an unambiguous routing keyword.");

        string originalNamespace = original.TargetNamespace.Length == 0
            ? profile.Settings.PrimaryNamespaceRoutingKeyword : original.TargetNamespace;
        string namespaceTag = comparer.Equals(originalNamespace, managed.RoutingKeyword)
            ? original.TargetNamespace : managed.RoutingKeyword;

        return (namespaceTag, routingKeyword);
    }

    private static ResolvedMod ValidateNewRouting(GameProfile profile, ParsedMod original, ParsedMod updated)
    {
        var resolved = ModResolver.Resolve(updated, profile)
            ?? throw new ArgumentException("The new folder name does not resolve to a target in this profile.");

        if (updated.IsDisabled || SelectionMixEngine.GetConflictKey(resolved) is not { } newConflict)
            return resolved;

        var previous = ModResolver.Resolve(original, profile);
        var comparer = SelectionMixEngine.TargetConflictKeyComparer.Instance;
        if (previous is not null && comparer.Equals(SelectionMixEngine.GetConflictKey(previous), newConflict))
            return resolved;

        var enabledMods = ModScanner.ScanMods(profile).ParsedMods.Where(mod =>
            !mod.IsDisabled && !string.Equals(Path.GetFullPath(mod.FolderPath), original.FolderPath,
                StringComparison.OrdinalIgnoreCase));
        foreach (var other in ModResolver.Resolve(enabledMods, profile))
        {
            if (comparer.Equals(SelectionMixEngine.GetConflictKey(other), newConflict))
                throw new InvalidOperationException($"Disable {other.Mod.ModName} or this mod before changing its target.");
        }

        return resolved;
    }
}
