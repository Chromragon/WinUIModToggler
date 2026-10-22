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

    private static ResolvedMod? Resolve(
    ParsedMod mod,
    IReadOnlyDictionary<string, NamespaceDefinition> namespaceIndex)
    {
        if (string.IsNullOrWhiteSpace(mod.NamespaceRoutingKeyword))
            return null;

        // An unconfigured namespace is inferred from the filesystem convention.
        if (!namespaceIndex.TryGetValue(
                mod.NamespaceRoutingKeyword,
                out var namespaceDefinition))
        {
            return new ResolvedMod(
                mod,
                NamespaceDefinition: null,
                SectionDefinition: null,
                TargetDefinition: null);
        }

        SectionDefinition? section = null;
        TargetDefinition? target = null;

        if (!string.IsNullOrWhiteSpace(mod.Target))
        {
            foreach (var candidateSection in namespaceDefinition.Sections)
            {
                var targetIndex = BuildTargetIndex(candidateSection);

                if (!targetIndex.TryGetValue(mod.Target, out var matchedTarget))
                    continue;

                // The same target keyword resolves to multiple sections.
                if (section is not null)
                    return null;

                section = candidateSection;
                target = matchedTarget;
            }
        }

        return new ResolvedMod(
            mod,
            namespaceDefinition,
            section,
            target);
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