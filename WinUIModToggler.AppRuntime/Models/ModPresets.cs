using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public sealed class ModPreset
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> ModNormalizedFolderNames { get; set; } = [];

    // Keep the original JSON key so presets keep their menu order across this change.
    [JsonPropertyName("modsLastEditedAtUtc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ContextMenuPromotedAtUtc { get; set; }
}

public sealed record ModPresetMembershipChange(string PresetId, bool IncludeMod);

public sealed record PresetMembershipReplacement(
    string PresetId,
    string NormalizedFolderName,
    string ModName);

public enum PresetMixMode
{
    Replace = 0,
    MergeOverride = 1,
    MergeFill = 2
}

public enum MixLayerKind
{
    Manual = 0,
    Preset = 1
}

public sealed class SelectionMixLayer
{
    public Guid Id { get; set; }
    public MixLayerKind Kind { get; set; } = MixLayerKind.Manual;
    public string PresetId { get; set; } = string.Empty;
    public string PresetName { get; set; } = string.Empty;
    public PresetMixMode MixMode { get; set; } = PresetMixMode.MergeOverride;
    public List<string> AddedMods { get; set; } = [];
    public List<string> RemovedMods { get; set; } = [];

    public SelectionMixLayer() : this(Guid.NewGuid())
    {
    }

    [JsonConstructor]
    public SelectionMixLayer(Guid id)
    {
        Id = id;
    }
}

public sealed class GameProfileMixState
{
    public List<SelectionMixLayer> Layers { get; set; } = [];
    public List<string> LastExpectedEnabledMods { get; set; } = [];
}

public sealed record SelectionMixLayerSummary(
    Guid LayerId,
    int LayerIndex,
    MixLayerKind Kind,
    string PresetId,
    PresetMixMode? MixMode,
    string Title,
    string SummaryText,
    bool IsRemovable);

public sealed record SelectionMixSnapshot(
    IReadOnlyList<SelectionMixLayerSummary> Layers,
    int TotalEnabledCount,
    bool HasPresetLayers)
{
    public static SelectionMixSnapshot Empty { get; } = new([], 0, false);
}
