using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public sealed record TargetConflictKey(
    string NamespaceKeyword,
    string SectionKey,
    string TargetKey);

public sealed record SelectionMixEvaluationResult(
    HashSet<string> ExpectedEnabledMods,
    SelectionMixSnapshot Snapshot);

public static class SelectionMixEngine
{
    public static string GetNormalizedFolderName(ParsedMod mod, string disabledPrefix)
    {
        return ModFolderParser.StripDisabledPrefix(mod.FolderName, disabledPrefix);
    }

    public static TargetConflictKey? GetConflictKey(ResolvedMod mod)
    {
        if (mod.SectionDefinition is not null && mod.TargetDefinition is not null)
        {
            return new TargetConflictKey(
                mod.NamespaceRoutingKeyword,
                mod.SectionDefinition.Key,
                mod.TargetDefinition.Id);
        }

        if (!string.IsNullOrWhiteSpace(mod.Mod.Target))
        {
            return new TargetConflictKey(
                mod.NamespaceRoutingKeyword,
                string.Empty,
                mod.Mod.Target);
        }

        return null;
    }

    public static bool RecordManualDelta(
        List<SelectionMixLayer> layers,
        IEnumerable<string> addedMods,
        IEnumerable<string> removedMods,
        IReadOnlyList<ResolvedMod> resolvedMods,
        IReadOnlyDictionary<string, ModPreset> presetsById,
        string disabledPrefix)
    {
        var added = addedMods.Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
        var removed = removedMods.Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
        if (added.Count == 0 && removed.Count == 0)
            return false;

        bool hasManualTail = layers.Count > 0 && layers[^1].Kind == MixLayerKind.Manual;
        int baselineLayerCount = hasManualTail ? layers.Count - 1 : layers.Count;
        var baseline = baselineLayerCount == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : Evaluate(layers.GetRange(0, baselineLayerCount), resolvedMods, presetsById, disabledPrefix)
                .ExpectedEnabledMods;

        var layer = hasManualTail ? layers[^1] : new SelectionMixLayer();
        var addedSet = layer.AddedMods.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removedSet = layer.RemovedMods.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A toggle that restores the state from earlier layers cancels the manual edit.
        foreach (string name in removed)
        {
            addedSet.Remove(name);
            if (baseline.Contains(name))
                removedSet.Add(name);
            else
                removedSet.Remove(name);
        }

        foreach (string name in added)
        {
            removedSet.Remove(name);
            if (baseline.Contains(name))
                addedSet.Remove(name);
            else
                addedSet.Add(name);
        }

        layer.AddedMods = addedSet.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        layer.RemovedMods = removedSet.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        if (!hasManualTail)
            layers.Add(layer);

        CleanupEmptyManualLayers(layers);
        return true;
    }

    public static void ApplyPresetLayer(
        List<SelectionMixLayer> layers,
        ModPreset preset,
        PresetMixMode mode)
    {
        if (mode == PresetMixMode.Replace)
        {
            layers.Clear();
        }

        layers.Add(new SelectionMixLayer
        {
            Kind = MixLayerKind.Preset,
            PresetId = preset.Id,
            PresetName = preset.Name,
            MixMode = mode
        });
    }

    public static bool RemoveLayerAt(List<SelectionMixLayer> layers, int index)
    {
        if (index < 0 || index >= layers.Count)
            return false;

        layers.RemoveAt(index);
        MergeAdjacentManualLayers(layers);
        CleanupEmptyManualLayers(layers);
        return true;
    }

    public static void PruneMissingFromManualLayers(
        List<SelectionMixLayer> layers,
        IReadOnlySet<string> existingNormalizedMods)
    {
        foreach (var layer in layers)
        {
            if (layer.Kind != MixLayerKind.Manual)
                continue;

            layer.AddedMods.RemoveAll(name => !existingNormalizedMods.Contains(name));
            layer.RemovedMods.RemoveAll(name => !existingNormalizedMods.Contains(name));
        }

        MergeAdjacentManualLayers(layers);
        CleanupEmptyManualLayers(layers);
    }

    public static SelectionMixEvaluationResult Evaluate(
        IReadOnlyList<SelectionMixLayer> layers,
        IReadOnlyList<ResolvedMod> resolvedMods,
        IReadOnlyDictionary<string, ModPreset> presetsById,
        string disabledPrefix)
    {
        var resolvedByNorm = new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);
        foreach (var resolvedMod in resolvedMods)
        {
            string norm = GetNormalizedFolderName(resolvedMod.Mod, disabledPrefix);
            resolvedByNorm.TryAdd(norm, resolvedMod);
        }

        var activeByNorm = new Dictionary<string, ResolvedMod>(StringComparer.OrdinalIgnoreCase);
        var activeByConflictKey = new Dictionary<TargetConflictKey, string>(TargetConflictKeyComparer.Instance);
        var layerSummaries = new List<SelectionMixLayerSummary>(layers.Count);

        void TryEnable(ResolvedMod mod, bool allowOverride)
        {
            string norm = GetNormalizedFolderName(mod.Mod, disabledPrefix);
            if (activeByNorm.ContainsKey(norm))
                return;

            var conflictKey = GetConflictKey(mod);
            if (conflictKey is { } key && activeByConflictKey.TryGetValue(key, out string? existingNorm))
            {
                if (!allowOverride)
                    return;

                TryDisable(existingNorm);
            }

            activeByNorm[norm] = mod;
            if (conflictKey is { } assignedKey)
            {
                activeByConflictKey[assignedKey] = norm;
            }
        }

        bool TryDisable(string normalizedName)
        {
            if (!activeByNorm.TryGetValue(normalizedName, out var existing))
                return false;

            activeByNorm.Remove(normalizedName);

            var conflictKey = GetConflictKey(existing);
            if (conflictKey is { } key &&
                activeByConflictKey.TryGetValue(key, out string? mappedNorm) &&
                StringComparer.OrdinalIgnoreCase.Equals(mappedNorm, normalizedName))
            {
                activeByConflictKey.Remove(key);
            }

            return true;
        }

        int CountReplacements(KeyValuePair<string, ResolvedMod>[] enabledBefore) =>
            enabledBefore.Count(entry =>
                !activeByNorm.ContainsKey(entry.Key) &&
                GetConflictKey(entry.Value) is { } key &&
                activeByConflictKey.ContainsKey(key));

        for (int i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            var enabledBefore = activeByNorm.ToArray();

            if (layer.Kind == MixLayerKind.Manual)
            {
                foreach (string removed in layer.RemovedMods)
                {
                    TryDisable(removed);
                }

                foreach (string added in layer.AddedMods)
                {
                    if (resolvedByNorm.TryGetValue(added, out var mod))
                    {
                        TryEnable(mod, allowOverride: true);
                    }
                }

                int netChange = activeByNorm.Count - enabledBefore.Length;
                int removedCount = enabledBefore.Count(entry => !activeByNorm.ContainsKey(entry.Key));
                if (netChange == 0 && removedCount == 0)
                    continue;

                string title = i == 0 ? "Manual selection" : "Manual changes";
                string summary = i == 0
                    ? FormatCount(activeByNorm.Count, "mod")
                    : FormatLayerDelta(CountReplacements(enabledBefore), netChange)
                        ?? $"{removedCount} added, {removedCount} removed";

                layerSummaries.Add(new SelectionMixLayerSummary(
                    LayerId: layer.Id,
                    LayerIndex: i,
                    Kind: MixLayerKind.Manual,
                    PresetId: string.Empty,
                    MixMode: null,
                    Title: title,
                    SummaryText: summary,
                    IsRemovable: true));

                continue;
            }

            presetsById.TryGetValue(layer.PresetId, out var preset);
            string presetTitle = preset?.Name ?? layer.PresetName;
            bool isReplace = layer.MixMode == PresetMixMode.Replace;
            bool allowOverride = isReplace || layer.MixMode == PresetMixMode.MergeOverride;
            if (isReplace)
            {
                activeByNorm.Clear();
                activeByConflictKey.Clear();
            }

            int missingCount = 0;
            if (preset is not null)
            {
                foreach (string norm in preset.ModNormalizedFolderNames)
                {
                    if (resolvedByNorm.TryGetValue(norm, out var mod))
                        TryEnable(mod, allowOverride);
                    else
                        missingCount++;
                }
            }

            string? presetSummary = isReplace
                ? FormatCount(activeByNorm.Count, "mod")
                : FormatLayerDelta(CountReplacements(enabledBefore), activeByNorm.Count - enabledBefore.Length);
            if (missingCount > 0)
            {
                string missing = $"{missingCount} missing";
                presetSummary = presetSummary is null ? missing : $"{presetSummary}, {missing}";
            }

            layerSummaries.Add(new SelectionMixLayerSummary(
                LayerId: layer.Id,
                LayerIndex: i,
                Kind: MixLayerKind.Preset,
                PresetId: layer.PresetId,
                MixMode: layer.MixMode,
                Title: presetTitle,
                SummaryText: presetSummary ?? "No changes",
                IsRemovable: true));
        }

        var expectedSet = activeByNorm.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool hasPresetLayers = layers.Any(x => x.Kind == MixLayerKind.Preset);

        return new SelectionMixEvaluationResult(
            ExpectedEnabledMods: expectedSet,
            Snapshot: new SelectionMixSnapshot(
                Layers: layerSummaries,
                TotalEnabledCount: expectedSet.Count,
                HasPresetLayers: hasPresetLayers));
    }

    private static void ApplyDeltaToManualLayer(
        SelectionMixLayer targetLayer,
        bool isBaseLayer,
        IEnumerable<string> addedMods,
        IEnumerable<string> removedMods)
    {
        var addedSet = targetLayer.AddedMods.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removedSet = targetLayer.RemovedMods.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (string removed in removedMods)
        {
            if (addedSet.Remove(removed))
                continue;

            if (!isBaseLayer)
                removedSet.Add(removed);
        }

        foreach (string added in addedMods)
        {
            removedSet.Remove(added);
            addedSet.Add(added);
        }

        targetLayer.AddedMods = addedSet.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        targetLayer.RemovedMods = removedSet.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void MergeAdjacentManualLayers(List<SelectionMixLayer> layers)
    {
        for (int i = layers.Count - 1; i > 0; i--)
        {
            if (layers[i].Kind == MixLayerKind.Manual && layers[i - 1].Kind == MixLayerKind.Manual)
            {
                ApplyDeltaToManualLayer(
                    layers[i - 1],
                    isBaseLayer: (i - 1) == 0,
                    layers[i].AddedMods,
                    layers[i].RemovedMods);

                layers.RemoveAt(i);
            }
        }
    }

    private static void CleanupEmptyManualLayers(List<SelectionMixLayer> layers)
    {
        for (int i = layers.Count - 1; i >= 0; i--)
        {
            if (layers[i].Kind == MixLayerKind.Manual &&
                layers[i].AddedMods.Count == 0 &&
                layers[i].RemovedMods.Count == 0)
            {
                layers.RemoveAt(i);
            }
        }
    }

    private static string FormatCount(int count, string singular) =>
        count == 1 ? $"1 {singular}" : $"{count} {singular}s";

    private static string? FormatLayerDelta(int replaced, int netChange)
    {
        var parts = new List<string>(2);
        if (replaced > 0)
            parts.Add($"⇄ {replaced}");
        if (netChange > 0)
            parts.Add($"+{netChange}");
        else if (netChange < 0)
            parts.Add($"−{-netChange}");

        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }

    internal sealed class TargetConflictKeyComparer : IEqualityComparer<TargetConflictKey>
    {
        public static readonly TargetConflictKeyComparer Instance = new();

        public bool Equals(TargetConflictKey? x, TargetConflictKey? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null) return false;

            return StringComparer.OrdinalIgnoreCase.Equals(x.NamespaceKeyword, y.NamespaceKeyword) &&
                   StringComparer.OrdinalIgnoreCase.Equals(x.SectionKey, y.SectionKey) &&
                   StringComparer.OrdinalIgnoreCase.Equals(x.TargetKey, y.TargetKey);
        }

        public int GetHashCode(TargetConflictKey obj)
        {
            return HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.NamespaceKeyword),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SectionKey),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.TargetKey));
        }
    }
}
