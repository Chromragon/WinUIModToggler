using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed record ModListItemViewModel(ResolvedMod Resolved, string? IconPath)
{
    public ParsedMod ParsedMod => Resolved.Mod;
    public string FolderPath => ParsedMod.FolderPath;
    public string FolderName => ParsedMod.FolderName;
    public string Name => ParsedMod.ModName;
    public string Namespace => Resolved.NamespaceRoutingKeyword;
    public string TargetName => Resolved.TargetDisplayName;
    public bool HasIcon => IconPath is not null;
    public bool HasAuthor => !string.IsNullOrWhiteSpace(ParsedMod.Author);
    public bool HasVersion => !string.IsNullOrWhiteSpace(ParsedMod.Version);
    public string AuthorDisplay => ParsedMod.Author ?? "Unspecified";
    public string VersionDisplay => ParsedMod.Version ?? "Unspecified";

    private string? SectionName => Resolved.SectionDefinition?.DisplayName;

    public string TargetDisplay => string.IsNullOrWhiteSpace(TargetName) ? "No target" : TargetName;

    public string TargetLocationDisplay =>
        SectionName is { Length: > 0 } section
        && !string.IsNullOrWhiteSpace(TargetName)
        && !string.Equals(section, TargetName, StringComparison.OrdinalIgnoreCase)
            ? $"{Namespace} › {section}"
            : Namespace;

    public string Description => string.Join(" · ", new[] { Namespace, SectionName ?? TargetName, ParsedMod.Author }
        .Where(value => !string.IsNullOrWhiteSpace(value)));
}
