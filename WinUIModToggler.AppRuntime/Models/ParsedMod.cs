namespace WinUIModToggler.AppRuntime.Models;

public sealed class UnresolvedMod
{
    public string FolderName { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }
    public ParsedMod? ParsedMod { get; init; }
    public string Reason { get; init; } = "The folder name does not follow the mod naming convention.";
}

public sealed class ParsedMod
{
    // Filesystem
    public string FolderName { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }

    // Parsed Convention
    internal bool HasExplicitNamespace { get; init; }
    public string NamespaceRoutingKeyword { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string ModName { get; set; } = string.Empty;
    public string? Author { get; set; }
    public string? Version { get; set; }
}

// My preference is ResolvedMod if this type is specifically the output of the resolution pipeline
public sealed record ResolvedMod(
    ParsedMod Mod,
    NamespaceDefinition? NamespaceDefinition,
    SectionDefinition? SectionDefinition,
    TargetDefinition? TargetDefinition)
{
    public string NamespaceRoutingKeyword =>
        NamespaceDefinition?.RoutingKeyword
        ?? Mod.NamespaceRoutingKeyword;

    public string TargetDisplayName =>
        TargetDefinition?.DisplayName
        ?? Mod.Target;

    public bool IsNamespaceManaged =>
        NamespaceDefinition is not null;
}