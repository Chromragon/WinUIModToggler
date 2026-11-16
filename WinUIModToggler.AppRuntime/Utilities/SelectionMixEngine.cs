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
        IEnumerable<string> removedMods)
    {
        var addedList = addedMods
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var removedList = removedMods
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (addedList.Count == 0 && removedList.Count == 0)
            return false;

        if (layers.Count == 0 || layers[^1].Kind != MixLayerKind.Manual)
        {
            layers.Add(new SelectionMixLayer { Kind = MixLayerKind.Manual });
        }

        int layerIndex = layers.Count - 1;
        ApplyDeltaToManualLayer(layers[layerIndex], isBaseLayer: layerIndex == 0, addedList, removedList);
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

        bool TryEnable(ResolvedMod mod, bool allowOverride, out bool replaced)
        {
            replaced = false;
            string norm = GetNormalizedFolderName(mod.Mod, disabledPrefix);
            if (activeByNorm.ContainsKey(norm))
                return false;

            var conflictKey = GetConflictKey(mod);
            if (conflictKey is { } key && activeByConflictKey.TryGetValue(key, out string? existingNorm))
            {
                if (!allowOverride)
                    return false;

                TryDisable(existingNorm);
                replaced = true;
            }

            activeByNorm[norm] = mod;
            if (conflictKey is { } assignedKey)
            {
                activeByConflictKey[assignedKey] = norm;
            }

            return true;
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

        for (int i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];

            if (layer.Kind == MixLayerKind.Manual)
            {
                int addedCount = 0;
                int removedCount = 0;

                foreach (string removed in layer.RemovedMods)
                {
                    if (TryDisable(removed))
                        removedCount++;
                }

                foreach (string added in layer.AddedMods)
                {
                    if (resolvedByNorm.TryGetValue(added, out var mod) &&
                        TryEnable(mod, allowOverride: true, out _))
                    {
                        addedCount++;
                    }
                }

                string title = i == 0 ? "Manual selection" : "Manual changes";
                string summary = i == 0
                    ? FormatCount(activeByNorm.Count, "mod")
                    : FormatManualDeltaSummary(addedCount, removedCount);

                layerSummaries.Add(new SelectionMixLayerSummary(
                    LayerIndex: i,
                    Kind: MixLayerKind.Manual,
                    PresetId: string.Empty,
                    MixMode: null,
                    Title: title,
                    SummaryText: summary,
                    IsRemovable: false));

                continue;
            }

            presetsById.TryGetValue(layer.PresetId, out var preset);
            string presetTitle = preset?.Name ?? layer.PresetName;
            string modeLabel = layer.MixMode switch
            {
                PresetMixMode.Replace => "Replace",
                PresetMixMode.MergeOverride => "Override",
                PresetMixMode.MergeFill => "Fill",
                _ => "Preset"
            };

            int presetAdded = 0;
            int presetReplaced = 0;
            int presetMissing = 0;

            if (layer.MixMode == PresetMixMode.Replace)
            {
                activeByNorm.Clear();
                activeByConflictKey.Clear();

                if (preset is not null)
                {
                    foreach (string norm in preset.ModNormalizedFolderNames)
                    {
                        if (!resolvedByNorm.TryGetValue(norm, out var mod))
                        {
                            presetMissing++;
                            continue;
                        }

                        if (TryEnable(mod, allowOverride: true, out _))
                            presetAdded++;
                    }
                }

                layerSummaries.Add(new SelectionMixLayerSummary(
                    LayerIndex: i,
                    Kind: MixLayerKind.Preset,
                    PresetId: layer.PresetId,
                    MixMode: layer.MixMode,
                    Title: $"{presetTitle} · {modeLabel}",
                    SummaryText: FormatReplaceSummary(activeByNorm.Count, presetMissing),
                    IsRemovable: true));
            }
            else
            {
                bool allowOverride = layer.MixMode == PresetMixMode.MergeOverride;

                if (preset is not null)
                {
                    foreach (string norm in preset.ModNormalizedFolderNames)
                    {
                        if (!resolvedByNorm.TryGetValue(norm, out var mod))
                        {
                            presetMissing++;
                            continue;
                        }

                        if (TryEnable(mod, allowOverride, out bool didReplace))
                        {
                            if (didReplace)
                                presetReplaced++;
                            else
                                presetAdded++;
                        }
                    }
                }

                layerSummaries.Add(new SelectionMixLayerSummary(
                    LayerIndex: i,
                    Kind: MixLayerKind.Preset,
                    PresetId: layer.PresetId,
                    MixMode: layer.MixMode,
                    Title: $"{presetTitle} · {modeLabel}",
                    SummaryText: FormatMergeSummary(presetAdded, presetReplaced, presetMissing),
                    IsRemovable: true));
            }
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

    private static string FormatManualDeltaSummary(int added, int removed)
    {
        var parts = new List<string>(2);
        if (added > 0) parts.Add($"+{added}");
        if (removed > 0) parts.Add($"-{removed}");
        return parts.Count > 0 ? string.Join(", ", parts) : "No changes";
    }

    private static string FormatReplaceSummary(int enabledCount, int missingCount)
    {
        string baseText = FormatCount(enabledCount, "mod");
        return missingCount > 0 ? $"{baseText} · {missingCount} missing" : baseText;
    }

    private static string FormatMergeSummary(int added, int replaced, int missing)
    {
        var parts = new List<string>(3);
        if (added > 0) parts.Add($"+{added}");
        if (replaced > 0) parts.Add($"{replaced} replaced");
        if (missing > 0) parts.Add($"{missing} missing");
        return parts.Count > 0 ? string.Join(" · ", parts) : "No changes";
    }

    private sealed class TargetConflictKeyComparer : IEqualityComparer<TargetConflictKey>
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
