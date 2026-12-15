using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public sealed class GameProfile
{
    public const string CacheDirectoryName = ".cache";
    public const string LegacyPreviewCacheDirectoryName = "PreviewCache";

    public string ProfileFolderPath { get; init; } = string.Empty;
    public GameProfileSettings Settings { get; init; } = new();
    public List<NamespaceDefinition> Namespaces { get; init; } = [];
}

public sealed class GameProfileSettings
{
    public string ProfileId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string DisabledFolderPrefix { get; set; } = "DISABLED ";
    public string ModsFolderPath { get; set; } = string.Empty;
    public bool IsProfileEnabled { get; set; } = false;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ToggleLoaderConfigPath { get; set; }

    public bool KeepModToggleSnapshots { get; set; }

    public string SelectedCardThemeId { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LightCardThemeId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DarkCardThemeId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LightColorPresetId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DarkColorPresetId { get; set; }

    public string PrimaryNamespaceRoutingKeyword { get; set; } = string.Empty;

    public string? GetColorPresetOverride(bool isLight) => isLight ? LightColorPresetId : DarkColorPresetId;

    public string GetCardThemeOverride(bool isLight)
    {
        string? modeThemeId = isLight ? LightCardThemeId : DarkCardThemeId;
        if (modeThemeId is not null)
            return modeThemeId;

        // Missing mode fields inherit a legacy explicit choice. Empty mode fields opt into the app setting.
        return string.Equals(SelectedCardThemeId, CardTheme.LegacyDefaultId, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : SelectedCardThemeId ?? string.Empty;
    }
}

public sealed class NamespaceDefinition
{
    public string RoutingKeyword { get; set; } = string.Empty;
    public string NamespaceFolderPath { get; init; } = string.Empty;
    public List<DimensionDefinition> Dimensions { get; set; } = [];
    public List<SectionDefinition> Sections { get; set; } = [];
}

public sealed class SectionDefinition
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("dimensions")]
    public Dictionary<string, string> Dimensions { get; set; } = [];

    [JsonIgnore]
    public Dictionary<string, string> DimensionValues
    {
        get => Dimensions;
        set => Dimensions = value;
    }

    public List<TargetDefinition> Targets { get; set; } = [];
}

public sealed class TargetDefinition
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public List<string> Keywords { get; set; } = new();
}

public sealed class DimensionDefinition
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public List<DimensionValueDefinition> Values { get; set; } = [];
}

public sealed class DimensionValueDefinition
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}
