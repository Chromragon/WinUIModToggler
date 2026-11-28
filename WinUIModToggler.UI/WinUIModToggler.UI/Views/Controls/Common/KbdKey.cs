namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed record KbdKey(string Label, bool ShowWindowsLogo = false, string? Caption = null)
{
    public string? DisplayText => ShowWindowsLogo ? Caption : Label;
}
