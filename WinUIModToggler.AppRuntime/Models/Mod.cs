namespace WinUIModToggler.AppRuntime.Models;

public sealed class Mod
{
    // Filesystem
    public string FolderName { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }

    // Parsed Convention
    public string TargetNamespace { get; set; } = "Character";
    public string Target { get; set; } = string.Empty;
    public string ModName { get; set; } = string.Empty;
    public string? Author { get; set; }
    public string? Version { get; set; }
}