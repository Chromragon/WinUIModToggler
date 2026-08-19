using System.Diagnostics;

namespace WinUIModToggler.UI.Utilities;

internal static class ExplorerLauncher
{
    public static void OpenFolder(string folderPath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = folderPath,
            UseShellExecute = true,
            Verb = "open"
        });
    }
}