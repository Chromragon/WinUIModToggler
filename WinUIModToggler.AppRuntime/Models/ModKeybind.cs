namespace WinUIModToggler.AppRuntime.Models;

public enum ModShortcutKind
{
    Key,
    Back
}

public sealed record ModShortcut(ModShortcutKind Kind, string Value);

public sealed record ModKeybind(
    string RelativePath,
    int SectionIndex,
    string SectionName,
    string? Type,
    string? Condition,
    string Revision,
    IReadOnlyList<ModShortcut> Shortcuts);
