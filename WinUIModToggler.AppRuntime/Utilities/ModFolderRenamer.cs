namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModFolderRenamer
{
    public static void MoveTo(string source, string destination)
    {
        if (string.Equals(source, destination, StringComparison.Ordinal))
            return;

        if (!string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(source, destination);
            return;
        }

        // A case-only rename needs an intermediate path on Windows.
        string temporaryPath = Path.Combine(Path.GetDirectoryName(source)!, Guid.NewGuid().ToString("N"));
        Directory.Move(source, temporaryPath);
        try
        {
            Directory.Move(temporaryPath, destination);
        }
        catch
        {
            Directory.Move(temporaryPath, source);
            throw;
        }
    }
}