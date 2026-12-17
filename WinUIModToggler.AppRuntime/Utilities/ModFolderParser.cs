using System.Text.RegularExpressions;

namespace WinUIModToggler.AppRuntime.Utilities;

internal sealed record ModFolderParseResult(
    string FolderName,
    string NormalizedFolderName,
    bool IsDisabled,
    string TargetNamespace,
    string Target,
    string? Author,
    string ModName,
    string? Version
);

internal static class ModFolderParser
{
    // <Target> (<Author>) - <Mod Name>
    // <Target> - <Mod Name>
    private static readonly Regex ConventionRegex =
        new(
            @"^(?<target>.+?)(?:\s*\((?<author>[^)]*)\))?\s*-\s*(?<mod>.+)$",
            RegexOptions.Compiled);

    // [Namespace] (<Author>) - <Mod Name> with no target.
    private static readonly Regex UntargetedConventionRegex =
        new(
            @"^\((?<author>[^)]*)\)\s*-\s*(?<mod>.+)$",
            RegexOptions.Compiled);

    // [Namespace]
    private static readonly Regex NamespaceRegex =
        new(
            @"^\[(?<namespace>[^\]]+)\]\s*(?<rest>.+)$",
            RegexOptions.Compiled);

    // Optional trailing version
    private static readonly Regex VersionRegex =
        new(
            @"^(?<name>.+?)\s+v(?<version>\d+(?:\.\d+)*)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool TryParse(
        string folderName,
        string disabledPrefix,
        out ModFolderParseResult result)
    {
        result = default!;

        bool isDisabled = IsDisabled(folderName, disabledPrefix);
        string normalized = StripDisabledPrefix(folderName, disabledPrefix);

        if (string.IsNullOrWhiteSpace(normalized))
            return false;

        string targetNamespace = string.Empty;
        string remainder = normalized;

        Match namespaceMatch = NamespaceRegex.Match(normalized);

        if (namespaceMatch.Success)
        {
            targetNamespace = namespaceMatch.Groups["namespace"].Value.Trim();
            remainder = namespaceMatch.Groups["rest"].Value.Trim();

            if (string.IsNullOrWhiteSpace(targetNamespace))
                return false;
        }

        // A parenthesized author can stand alone when the folder has an explicit namespace.
        Match match = targetNamespace.Length > 0 ? UntargetedConventionRegex.Match(remainder) : Match.Empty;
        if (!match.Success)
            match = ConventionRegex.Match(remainder);

        string target;
        string? author;
        string modName;

        if (match.Success)
        {
            target = match.Groups["target"].Value.Trim();
            if (match.Groups["target"].Success && target.Length == 0)
                return false;

            author = match.Groups["author"].Success
                ? match.Groups["author"].Value.Trim()
                : null;

            modName = match.Groups["mod"].Value.Trim();
        }
        else if (targetNamespace.Length > 0)
        {
            // An explicit namespace can introduce an untargeted mod, such as [Misc] TileGUI.
            target = string.Empty;
            author = null;
            modName = remainder.Trim();
        }
        else
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(modName))
            return false;

        string? version = null;

        Match versionMatch = VersionRegex.Match(modName);

        if (versionMatch.Success)
        {
            modName = versionMatch.Groups["name"].Value.Trim();
            version = versionMatch.Groups["version"].Value;
        }

        if (string.IsNullOrWhiteSpace(author))
        {
            author = null;
        }

        result = new ModFolderParseResult(
            FolderName: folderName,
            NormalizedFolderName: normalized,
            IsDisabled: isDisabled,
            TargetNamespace: targetNamespace,
            Target: target,
            Author: author,
            ModName: modName,
            Version: version);

        return true;
    }

    public static bool IsDisabled(
        string folderName,
        string disabledPrefix)
    {
        return !string.IsNullOrWhiteSpace(disabledPrefix)
            && folderName.StartsWith(
                disabledPrefix,
                StringComparison.Ordinal);
    }

    internal static string ReplaceNamespaceTag(string normalizedName, string currentKeyword, string newKeyword)
    {
        var tag = NamespaceRegex.Match(normalizedName).Groups["namespace"];
        if (!tag.Success || !string.Equals(tag.Value.Trim(), currentKeyword, StringComparison.OrdinalIgnoreCase))
            return normalizedName;

        return string.Concat(normalizedName.AsSpan(0, tag.Index), newKeyword,
            normalizedName.AsSpan(tag.Index + tag.Length));
    }

    internal static string? GetNameWithoutNamespaceTag(string normalizedName, string keyword)
    {
        var match = NamespaceRegex.Match(normalizedName);
        return match.Success && string.Equals(match.Groups["namespace"].Value.Trim(), keyword, StringComparison.OrdinalIgnoreCase)
            ? match.Groups["rest"].Value.TrimStart()
            : null;
    }

    public static string StripDisabledPrefix(
        string folderName,
        string disabledPrefix)
    {
        return IsDisabled(folderName, disabledPrefix)
            ? folderName[disabledPrefix.Length..]
            : folderName;
    }
}
