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
        bool hasNamespace = !string.IsNullOrWhiteSpace(targetNamespace);
        bool hasTarget = !string.IsNullOrWhiteSpace(target);
        bool hasAuthor = !string.IsNullOrWhiteSpace(author);
        // An empty author field keeps a dash in an untargeted mod name unambiguous.
        bool writeAuthorField = hasTarget ? hasAuthor : hasNamespace && (hasAuthor || modName?.Contains('-') == true);

        if (isDisabled && !string.IsNullOrWhiteSpace(disabledPrefix))
        {
            builder.Append(disabledPrefix);
        }

        if (hasNamespace)
        {
            builder.Append('[');
            builder.Append(targetNamespace);
            builder.Append("] ");
        }

        if (hasTarget)
            builder.Append(target);

        if (writeAuthorField)
        {
            if (hasTarget)
                builder.Append(' ');
            builder.Append('(');
            builder.Append(hasAuthor ? author : null);
            builder.Append(')');
        }

        if (hasTarget || writeAuthorField)
            builder.Append(" - ");

        builder.Append(modName);

        if (!string.IsNullOrWhiteSpace(version))
        {
            builder.Append(" v");
            builder.Append(version);
        }

        return builder.ToString();
    }
}