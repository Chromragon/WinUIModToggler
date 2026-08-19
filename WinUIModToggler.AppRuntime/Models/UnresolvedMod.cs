namespace WinUIModToggler.AppRuntime.Models;

public sealed class UnresolvedMod
{
    public string FolderName { get; set; } = default!;
    public string FolderPath { get; set; } = default!;
    public bool IsDisabled { get; set; }
}
