namespace WinUIModToggler.AppRuntime.Models;

public abstract record ModTargetChange(string NamespaceKeyword)
{
    public sealed record Managed(string NamespaceKeyword, string SectionKey, string TargetId)
        : ModTargetChange(NamespaceKeyword);

    public sealed record Inferred(string NamespaceKeyword, string? Target)
        : ModTargetChange(NamespaceKeyword);
}
