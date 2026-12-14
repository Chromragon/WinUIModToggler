using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModResolver
{
    public static ResolvedMod? Resolve(
        ParsedMod mod,
        GameProfile profile)
    {
        var namespaceIndex = BuildNamespaceIndex(profile);
        return Resolve(mod, namespaceIndex);
    }

    public static IReadOnlyList<ResolvedMod> Resolve(
        IEnumerable<ParsedMod> mods,
        GameProfile profile)
    {
        var namespaceIndex = BuildNamespaceIndex(profile);

        return mods
            .Select(mod => Resolve(mod, namespaceIndex))
            .OfType<ResolvedMod>()
            .ToList();
    }

    public static string? FindTargetKeyword(
        GameProfile profile,
        NamespaceDefinition ns,
        SectionDefinition section,
        TargetDefinition target,
        string preferredKeyword)
    {
        var index = BuildNamespaceIndex(profile);
        var candidate = new ParsedMod { NamespaceRoutingKeyword = ns.RoutingKeyword, HasExplicitNamespace = true };
        foreach (string keyword in target.Keywords.Prepend(preferredKeyword))
        {
            if (string.IsNullOrWhiteSpace(keyword) || keyword != keyword.Trim()
                || keyword.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || keyword.Contains('-') || keyword.Contains('(') || keyword.Contains(')'))
            {
                continue;
            }

            candidate.Target = keyword;
            var resolved = Resolve(candidate, index);
            if (resolved is not null && resolved.SectionDefinition == section && resolved.TargetDefinition == target)
                return keyword;
        }

        return null;
    }

    internal static IEnumerable<(ParsedMod Mod, string Reason)> FindUnresolvedMods(
        IEnumerable<ParsedMod> mods, GameProfile profile)
    {
        var namespaceIndex = BuildNamespaceIndex(profile);
        foreach (var mod in mods)
        {
            if (Resolve(mod, namespaceIndex, out bool matchesMultipleSections) is null)
                yield return (mod, DescribeUnresolvedMod(mod, namespaceIndex, matchesMultipleSections));
        }
    }

    private static string DescribeUnresolvedMod(
        ParsedMod mod,
        IReadOnlyDictionary<string, NamespaceDefinition> namespaceIndex,
        bool matchesMultipleSections)
    {
        if (string.IsNullOrWhiteSpace(mod.NamespaceRoutingKeyword))
            return "The folder has no namespace and the profile has no primary namespace.";

        if (!namespaceIndex.TryGetValue(mod.NamespaceRoutingKeyword, out var namespaceDefinition))
            return $"Namespace “{mod.NamespaceRoutingKeyword}” is no longer available.";

        string namespaceName = namespaceDefinition.RoutingKeyword;
        if (string.IsNullOrWhiteSpace(mod.Target))
            return $"The managed namespace {namespaceName} requires a target.";

        return matchesMultipleSections
            ? $"“{mod.Target}” matches multiple sections in {namespaceName}."
            : $"No section in {namespaceName} matches “{mod.Target}”.";
    }

    private static ResolvedMod? Resolve(
        ParsedMod mod,
        IReadOnlyDictionary<string, NamespaceDefinition> namespaceIndex) =>
        Resolve(mod, namespaceIndex, out _);

    private static ResolvedMod? Resolve(
        ParsedMod mod,
        IReadOnlyDictionary<string, NamespaceDefinition> namespaceIndex,
        out bool matchesMultipleSections)
    {
        matchesMultipleSections = false;
        if (string.IsNullOrWhiteSpace(mod.NamespaceRoutingKeyword))
            return null;

        if (!namespaceIndex.TryGetValue(mod.NamespaceRoutingKeyword, out var namespaceDefinition))
        {
            // Only a tag in the folder name can introduce an inferred namespace.
            if (!mod.HasExplicitNamespace)
                return null;

            return new ResolvedMod(
                mod,
                NamespaceDefinition: null,
                SectionDefinition: null,
                TargetDefinition: null);
        }

        if (string.IsNullOrWhiteSpace(mod.Target))
            return null;

        ResolvedMod? resolved = null;
        foreach (var section in namespaceDefinition.Sections)
        {
            var targetIndex = BuildTargetIndex(section);

            if (!targetIndex.TryGetValue(mod.Target, out var target))
                continue;

            // The same target keyword resolves to multiple sections.
            if (resolved is not null)
            {
                matchesMultipleSections = true;
                return null;
            }

            resolved = new ResolvedMod(mod, namespaceDefinition, section, target);
        }

        return resolved;
    }

    private static Dictionary<string, NamespaceDefinition> BuildNamespaceIndex(
        GameProfile profile)
    {
        var index = new Dictionary<string, NamespaceDefinition>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var namespaceDefinition in profile.Namespaces)
        {
            if (!string.IsNullOrWhiteSpace(namespaceDefinition.RoutingKeyword))
            {
                index.TryAdd(
                    namespaceDefinition.RoutingKeyword,
                    namespaceDefinition);
            }
        }

        return index;
    }

    private static Dictionary<string, TargetDefinition> BuildTargetIndex(
        SectionDefinition section)
    {
        var index = new Dictionary<string, TargetDefinition>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var target in section.Targets)
        {
            foreach (var keyword in target.Keywords)
            {
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    index.TryAdd(keyword, target);
                }
            }
        }

        return index;
    }
}