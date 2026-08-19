using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public sealed class GameProfile
{
    public string ProfileFolderPath { get; init; } = string.Empty;
    public GameProfileSettings Settings { get; init; } = new();
    public List<DimensionDefinition> Dimensions { get; init; } = [];
    public List<CharacterDefinition> Characters { get; init; } = [];
}

public sealed class GameProfileSettings
{
    public string ProfileId { get; set; } = string.Empty;
    public string GameDisplayName { get; set; } = string.Empty;
    public string ModsFolderPath { get; set; } = string.Empty;
    public string DisabledFolderPrefix { get; set; } = "DISABLED ";
    public bool IsProfileEnabled { get; set; } = false;
    public string SelectedCardStyleId { get; set; } = string.Empty;
}

public sealed class CharacterDefinition
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SelectedBaseOutfitId { get; set; }
    public Dictionary<string, string> Dimensions { get; set; } = new();
    public List<OutfitVariantDefinition> OutfitVariants { get; set; } = new();
}

public sealed class OutfitVariantDefinition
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