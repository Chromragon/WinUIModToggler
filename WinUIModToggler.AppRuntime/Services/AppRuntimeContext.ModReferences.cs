using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.AppRuntime.Services;

public sealed partial class AppRuntimeContext
{
    private static void RepairPrimaryNamespaceReferences(GameProfile profile, IReadOnlyList<ParsedMod> mods,
        List<ModPreset> presets, GameProfileMixState mix)
    {
        string primary = profile.Settings.PrimaryNamespaceRoutingKeyword;
        if (string.IsNullOrWhiteSpace(primary))
            return;

        string prefix = profile.Settings.DisabledFolderPrefix;
        var comparer = StringComparer.OrdinalIgnoreCase;
        var exactNames = new HashSet<string>(comparer);
        var implicitNames = new Dictionary<string, string?>(comparer);
        foreach (var mod in mods)
        {
            string name = SelectionMixEngine.GetNormalizedFolderName(mod, prefix);
            exactNames.Add(name);
            if (mod.HasExplicitNamespace)
                continue;

            string key = name.TrimStart();
            if (!implicitNames.TryAdd(key, name))
                implicitNames[key] = null;
        }

        if (implicitNames.Count == 0)
            return;

        string FindCurrentName(string savedName)
        {
            if (string.IsNullOrWhiteSpace(savedName) || exactNames.Contains(savedName) ||
                ModFolderParser.GetNameWithoutNamespaceTag(savedName, primary) is not { } untagged ||
                !implicitNames.TryGetValue(untagged, out var currentName))
            {
                return savedName;
            }

            return currentName ?? savedName;
        }

        var rollback = new Stack<Action>();
        try
        {
            UpdateModFolderReferences(profile.Settings.ProfileId, presets, mix, FindCurrentName, rollback);
        }
        catch (Exception failure)
        {
            RollbackFolderReferenceChanges(rollback, failure, "The mod reference repair failed and some changes could not be reverted.");
            throw;
        }
    }

    private static void UpdateModFolderReferences(string profileId, List<ModPreset> presets, GameProfileMixState mix,
        Func<string, string> updateName, Stack<Action> rollback)
    {
        UpdateLists(presets.Select(preset => preset.ModNormalizedFolderNames),
            () => UserWorkspaceStorage.SavePresets(profileId, presets));
        UpdateLists(mix.Layers.SelectMany(layer => new[] { layer.AddedMods, layer.RemovedMods })
            .Append(mix.LastExpectedEnabledMods), () => UserWorkspaceStorage.SaveMixState(profileId, mix));

        void UpdateLists(IEnumerable<List<string>> lists, Action save)
        {
            var originals = new List<(List<string> Entries, string[] Names)>();
            foreach (var entries in lists)
            {
                var updated = entries.Select(updateName).ToArray();
                if (entries.SequenceEqual(updated, StringComparer.Ordinal))
                    continue;

                originals.Add((entries, entries.ToArray()));
                entries.Clear();
                entries.AddRange(updated.Distinct(StringComparer.OrdinalIgnoreCase));
            }

            if (originals.Count == 0)
                return;

            save();
            rollback.Push(() =>
            {
                foreach (var (entries, names) in originals)
                {
                    entries.Clear();
                    entries.AddRange(names);
                }
                save();
            });
        }
    }

    private static void RollbackFolderReferenceChanges(Stack<Action> rollback, Exception failure, string message)
    {
        var rollbackFailures = new List<Exception>();
        foreach (var undo in rollback)
        {
            try { undo(); }
            catch (Exception ex) { rollbackFailures.Add(ex); }
        }

        if (rollbackFailures.Count > 0)
            throw new AggregateException(message, rollbackFailures.Prepend(failure));
    }
}
