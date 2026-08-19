namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModFolderRenamer
{
    public static string Rename(
        string folderPath,
        string disabledPrefix,
        string modName,
        string? author,
        string? version,
        string targetNamespace,
        string target,
        bool isDisabled) 
    {
        var newFolderName = ModFolderNameBuilder.Build(
            modName: modName,
            author: author,
            version: version,
            targetNamespace: targetNamespace,
            target: target,
            isDisabled: isDisabled,
            disabledPrefix: disabledPrefix);

        var parentDirectory = Path.GetDirectoryName(folderPath)!;
        var newFolderPath = Path.Combine(parentDirectory, newFolderName);

        if (string.Equals(
                folderPath,
                newFolderPath,
                StringComparison.OrdinalIgnoreCase))
        {
            return folderPath;
        }

        Directory.Move(folderPath, newFolderPath);

        return newFolderPath;
    }
}