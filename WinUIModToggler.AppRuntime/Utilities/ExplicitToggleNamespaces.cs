using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

internal sealed partial class ExplicitToggleNamespaces(GameProfileSettings settings)
{
    private readonly Dictionary<string, Dictionary<string, bool>> _declarationsByFolder =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _owners = new(StringComparer.OrdinalIgnoreCase);
    private bool _ownershipLoaded;

    public string[] GetUnsharedPersistedKeys(string folderPath)
    {
        folderPath = Path.GetFullPath(folderPath);
        var declarations = GetDeclarations(folderPath);
        if (!declarations.ContainsValue(true))
            return [];

        LoadOwnership();
        return declarations
            .Where(pair => pair.Value && _owners.TryGetValue(pair.Key, out var owners)
                && owners.Count == 1 && owners.Contains(folderPath))
            .Select(pair => pair.Key)
            .ToArray();
    }

    public bool HasEnabledOwner(string key)
    {
        LoadOwnership();
        return _owners.ContainsKey(key);
    }

    private void LoadOwnership()
    {
        if (_ownershipLoaded)
            return;

        string root = Path.GetFullPath(settings.ModsFolderPath);
        Register(root, ReadDeclarations(Directory.EnumerateFiles(root, "*.ini")));
        foreach (string folderPath in Directory.EnumerateDirectories(root))
        {
            if (IsDisabled(folderPath))
                continue;

            string owner = Path.GetFullPath(folderPath);
            Register(owner, GetDeclarations(owner));
        }

        _ownershipLoaded = true;
    }

    private void Register(string folderPath, Dictionary<string, bool> declarations)
    {
        foreach (string key in declarations.Keys)
        {
            if (!_owners.TryGetValue(key, out var owners))
                _owners[key] = owners = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            owners.Add(folderPath);
        }
    }

    private Dictionary<string, bool> GetDeclarations(string folderPath)
    {
        if (!_declarationsByFolder.TryGetValue(folderPath, out var declarations))
        {
            declarations = ReadDeclarations(EnumerateActiveIniFiles(folderPath));
            _declarationsByFolder.Add(folderPath, declarations);
        }

        return declarations;
    }

    private IEnumerable<string> EnumerateActiveIniFiles(string folderPath)
    {
        foreach (string file in Directory.EnumerateFiles(folderPath, "*.ini"))
        {
            if (!IsDisabled(file))
                yield return file;
        }

        foreach (string child in Directory.EnumerateDirectories(folderPath))
        {
            if (IsDisabled(child))
                continue;

            // A directory junction can point back into the scan. Leave explicit keys alone
            // when their ownership cannot be determined without following it.
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Cannot verify toggle ownership inside linked folder '{child}'.");

            foreach (string file in EnumerateActiveIniFiles(child))
                yield return file;
        }
    }

    private bool IsDisabled(string path)
    {
        string name = Path.GetFileName(path);
        return name.StartsWith("DISABLED", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(settings.DisabledFolderPrefix) &&
                name.StartsWith(settings.DisabledFolderPrefix, StringComparison.OrdinalIgnoreCase));
    }

    private Dictionary<string, bool> ReadDeclarations(IEnumerable<string> files)
    {
        var declarations = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            if (IsDisabled(file))
                continue;

            string? nameSpace = null;
            bool inPreamble = true;
            bool inConstants = false;
            foreach (string rawLine in File.ReadLines(file))
            {
                string line = rawLine.Trim();
                if (line.StartsWith('['))
                {
                    if (nameSpace is null)
                        break;

                    inPreamble = false;
                    inConstants = ConstantsHeader().IsMatch(line);
                    continue;
                }

                if (inPreamble)
                {
                    var declaration = NamespaceDeclaration().Match(line);
                    if (declaration.Success)
                        nameSpace = declaration.Groups[1].Value.Trim().ToLowerInvariant();

                    continue;
                }

                if (!inConstants)
                    continue;

                var variable = GlobalDeclaration().Match(line);
                if (!variable.Success)
                    continue;

                string key = $@"$\{nameSpace}\{variable.Groups["name"].Value}".ToLowerInvariant();
                bool persisted = variable.Groups["persist"].Success;
                declarations[key] = persisted || declarations.GetValueOrDefault(key);
            }
        }

        return declarations;
    }

    [GeneratedRegex(@"^namespace\s*=\s*([^=;:\[\]$\r\n]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamespaceDeclaration();

    [GeneratedRegex(@"^\[\s*Constants\s*\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ConstantsHeader();

    [GeneratedRegex(@"^(?:(?<persist>persistent|persist)\s+)?global\s+(?:(?<persist>persistent|persist)\s+)?\$(?<name>[a-z_][a-z0-9_]*)\s*(?:=|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GlobalDeclaration();
}
