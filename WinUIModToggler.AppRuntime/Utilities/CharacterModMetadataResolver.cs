using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class CharacterModMetadataResolver
{
    public static CharacterResolvedMod? Resolve(
        Mod mod,
        GameProfile profile)
    {
        var targetIndex = BuildTargetIndex(profile);
        return Resolve(mod, targetIndex);
    }

    public static IReadOnlyList<CharacterResolvedMod> Resolve(
        IEnumerable<Mod> mods,
        GameProfile profile)
    {
        var targetIndex = BuildTargetIndex(profile);

        return mods
            .Select(mod => Resolve(mod, targetIndex))
            .Where(resolved => resolved is not null)
            .Select(resolved => resolved!)
            .ToList();
    }

    private static CharacterResolvedMod? Resolve(
        Mod mod,
        IReadOnlyDictionary<string, CharacterTargetInfo> targetIndex)
    {
        if (!string.Equals(
                mod.TargetNamespace,
                "Character",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!targetIndex.TryGetValue(mod.Target, out var targetInfo))
        {
            return null;
        }

        return new CharacterResolvedMod(
            mod,
            targetInfo);
    }

    private static Dictionary<string, CharacterTargetInfo> BuildTargetIndex(
        GameProfile profile)
    {
        var index = new Dictionary<string, CharacterTargetInfo>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var character in profile.Characters)
        {
            foreach (var outfit in character.OutfitVariants)
            {
                var targetInfo = new CharacterTargetInfo(
                    character,
                    outfit);

                foreach (var keyword in outfit.Keywords)
                {
                    if (!string.IsNullOrWhiteSpace(keyword))
                    {
                        index.TryAdd(keyword, targetInfo);
                    }
                }
            }
        }

        return index;
    }
}