using System.Text;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class ModFolderNameBuilder
{
    public static string Build(
        string? modName,
        string? author,
        string targetNamespace,
        string target,
        string? version,
        bool isDisabled,
        string disabledPrefix)
    {
        var builder = new StringBuilder();

        if (isDisabled && !string.IsNullOrWhiteSpace(disabledPrefix))
        {
            builder.Append(disabledPrefix);
        }

        if (!string.IsNullOrWhiteSpace(targetNamespace))
        {
            builder.Append('[');
            builder.Append(targetNamespace);
            builder.Append("] ");
        }

        if (!string.IsNullOrWhiteSpace(target))
        {
            builder.Append(target);

            if (!string.IsNullOrWhiteSpace(author))
            {
                builder.Append(" (");
                builder.Append(author);
                builder.Append(')');
            }

            builder.Append(" - ");
        }

        builder.Append(modName);

        if (!string.IsNullOrWhiteSpace(version))
        {
            builder.Append(" v");
            builder.Append(version);
        }

        return builder.ToString();
    }
}