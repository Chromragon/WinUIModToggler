using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

public static partial class ModToggleSnapshots
{
    private const string StateFileName = "d3dx_user.ini";
    private const string SnapshotFileName = ".winuimodtoggler-toggles.txt";
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static string GetStatePath(string path)
    {
        path = Path.GetFullPath(path);
        if (Path.GetFileName(path).Equals("d3dx.ini", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Path.GetDirectoryName(path)!, StateFileName);

        if (!Path.GetFileName(path).Equals(StateFileName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose d3dx_user.ini or its neighboring d3dx.ini.", nameof(path));

        return path;
    }

    public static string? FindStateFile(GameProfileSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.ToggleLoaderConfigPath))
        {
            string path = GetStatePath(settings.ToggleLoaderConfigPath);
            return File.Exists(path) ? path : null;
        }

        if (string.IsNullOrWhiteSpace(settings.ModsFolderPath))
            return null;

        var folder = new DirectoryInfo(settings.ModsFolderPath);
        for (int level = 0; folder is not null && level < 4; level++, folder = folder.Parent)
        {
            string candidate = Path.Combine(folder.FullName, StateFileName);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    internal sealed record SavedToggles(string FolderPath, IReadOnlyList<string> ExplicitKeys);

    internal static Dictionary<ParsedMod, SavedToggles> Save(GameProfileSettings settings, IReadOnlyList<ParsedMod> outgoing)
    {
        var savedPaths = new Dictionary<ParsedMod, SavedToggles>();
        if (!settings.KeepModToggleSnapshots || outgoing.Count == 0)
            return savedPaths;

        TryFileOperation(() =>
        {
            string? path = FindStateFile(settings);
            if (path is null)
                return false;

            var state = new StateIni(settings, path);
            foreach (var mod in outgoing)
            {
                if (TryFileOperation(() => state.Save(mod)) is { } saved)
                    savedPaths[mod] = saved;
            }

            return true;
        });
        return savedPaths;
    }

    internal static void Restore(
        GameProfileSettings settings,
        IReadOnlyList<ParsedMod> incoming,
        IReadOnlyList<SavedToggles> disabledMods)
    {
        if (!settings.KeepModToggleSnapshots || (incoming.Count == 0 && disabledMods.Count == 0))
            return;

        TryFileOperation(() =>
        {
            string? path = FindStateFile(settings);
            if (path is null)
                return false;

            // The loader may have written new values while the folders were being renamed.
            var state = new StateIni(settings, path);
            state.Restore(incoming, disabledMods);
            return true;
        });
    }

    private sealed class StateIni
    {

        private readonly GameProfileSettings _settings;
        private readonly string _path;
        private readonly byte[] _original;
        private readonly bool _hasBom;
        private readonly string[] _lines;
        private readonly int _constantsStart;
        private readonly int _constantsEnd;
        private readonly ExplicitToggleNamespaces _explicitNamespaces;

        public StateIni(GameProfileSettings settings, string path)
        {
            _settings = settings;
            _explicitNamespaces = new ExplicitToggleNamespaces(settings);
            _path = path;
            _original = File.ReadAllBytes(path);
            _hasBom = _original.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF });
            string text = Utf8.GetString(_original.AsSpan(_hasBom ? 3 : 0));
            _lines = text.Split('\n');
            var sections = Enumerable.Range(0, _lines.Length)
                .Where(index => SectionHeader().IsMatch(_lines[index]))
                .ToArray();
            var constants = sections
                .Where(index => SectionHeader().Match(_lines[index]).Groups[1].Value
                    .Equals("Constants", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (constants.Length != 1)
                throw new InvalidDataException("Expected one [Constants] section in d3dx_user.ini.");

            _constantsStart = constants[0] + 1;
            _constantsEnd = sections.FirstOrDefault(index => index >= _constantsStart, _lines.Length);
        }

        private string? GetPrefix(string folderPath)
        {
            string relative = Path.GetRelativePath(Path.GetDirectoryName(_path)!, folderPath);
            if (IsOutside(relative))
            {
                // An explicitly chosen INI can belong to a loader that reaches this mods root through a junction.
                if (string.IsNullOrWhiteSpace(_settings.ToggleLoaderConfigPath))
                    return null;

                relative = Path.GetRelativePath(_settings.ModsFolderPath, folderPath);
                if (IsOutside(relative))
                    return null;

                relative = Path.Combine("mods", relative);
            }

            return "$\\" + relative.Replace('/', '\\') + "\\";
        }

        private static bool IsOutside(string relative) =>
            relative == ".." || relative.StartsWith(@"..\", StringComparison.Ordinal) || Path.IsPathRooted(relative);

        internal SavedToggles? Save(ParsedMod mod)
        {
            string? prefix = GetPrefix(mod.FolderPath);
            var explicitKeys = GetUnsharedKeys(mod.FolderPath);
            var capturedExplicitKeys = new List<string>();
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int index = _constantsStart; index < _constantsEnd; index++)
            {
                string line = _lines[index].TrimStart();
                if (TryReadSnapshotValue(line, out var explicitKey, out var explicitValue)
                    && explicitKeys.Contains(explicitKey))
                {
                    if (values.TryAdd(explicitKey, explicitValue))
                        capturedExplicitKeys.Add(explicitKey);
                }
                else if (prefix is not null && line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && TryReadSnapshotValue(line[prefix.Length..], out var name, out var value))
                {
                    values.TryAdd(name, value);
                }
            }

            if (values.Count == 0)
                return null;

            string snapshotPath = Path.Combine(mod.FolderPath, SnapshotFileName);
            if (File.Exists(snapshotPath))
            {
                foreach (string line in File.ReadLines(snapshotPath, Utf8))
                {
                    // A shared key may become unambiguous again after a copy is disabled.
                    if (TryReadSnapshotValue(line, out var key, out var value) && key.StartsWith(@"$\"))
                        values.TryAdd(key, value);
                }
            }

            WriteAtomic(snapshotPath,
                Utf8.GetBytes(string.Join("\n", values.Select(pair => $"{pair.Key} = {pair.Value}")) + "\n"));
            return new SavedToggles(mod.FolderPath, capturedExplicitKeys);
        }

        internal void Restore(IReadOnlyList<ParsedMod> incoming, IReadOnlyList<SavedToggles> disabledMods)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mod in incoming)
                TryFileOperation(() => { ReadSnapshot(mod, values); return true; });

            var disabledPrefixes = disabledMods.Select(mod => GetPrefix(mod.FolderPath)).OfType<string>().ToArray();
            var disabledExplicitKeys = disabledMods.SelectMany(mod => mod.ExplicitKeys)
                .Where(key => TryFileOperation(() => !_explicitNamespaces.HasEnabledOwner(key)))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (values.Count == 0 && disabledPrefixes.Length == 0 && disabledExplicitKeys.Count == 0)
                return;

            string ending = _lines.Any(line => line.EndsWith('\r')) ? "\r" : "";
            var updated = new List<string>(_lines);
            var restoredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var conflicts = new List<int>();
            int insertAt = FindRestoreInsertionIndex();
            for (int index = _constantsStart; index < _constantsEnd; index++)
            {
                string line = updated[index];
                string trimmed = line.Trim();
                var assignment = StateAssignment().Match(trimmed);
                int equals = trimmed.IndexOf('=');
                if (equals < 0)
                    continue;

                string key = assignment.Success
                    ? assignment.Groups[1].Value.TrimEnd()
                    : trimmed[..equals].TrimEnd();
                if (disabledExplicitKeys.Contains(key) ||
                    disabledPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    conflicts.Add(index);
                    continue;
                }

                if (!values.TryGetValue(key, out string? value))
                    continue;

                if (!assignment.Success || index >= insertAt || !restoredKeys.Add(key))
                {
                    conflicts.Add(index);
                    continue;
                }

                string canonicalKey = key.ToLowerInvariant();
                var previous = assignment.Groups[2];
                if (key != canonicalKey || previous.Value != value)
                {
                    int leadingWhitespace = line.Length - line.TrimStart().Length;
                    int valueStart = leadingWhitespace + previous.Index;
                    updated[index] = line[..leadingWhitespace] + canonicalKey
                        + line[(leadingWhitespace + key.Length)..valueStart] + value
                        + line[(valueStart + previous.Length)..];
                }
            }

            for (int index = conflicts.Count - 1; index >= 0; index--)
            {
                int conflict = conflicts[index];
                updated.RemoveAt(conflict);
                if (conflict < insertAt)
                    insertAt--;
            }

            var missing = values.Where(pair => !restoredKeys.Contains(pair.Key))
                .Select(pair => $"{pair.Key} = {pair.Value}{ending}")
                .ToArray();
            if (missing.Length > 0)
            {
                if (insertAt == updated.Count)
                {
                    if (updated[^1].Length == 0)
                        insertAt--;
                    else
                    {
                        if (!updated[^1].EndsWith('\r'))
                            updated[^1] += ending;
                        updated.Add("");
                    }
                }

                updated.InsertRange(insertAt, missing);
            }

            string output = (_hasBom ? "\uFEFF" : "") + string.Join('\n', updated);
            byte[] bytes = Utf8.GetBytes(output);
            if (!bytes.AsSpan().SequenceEqual(_original))
                WriteAtomic(_path, bytes, _original);
        }

        private int FindRestoreInsertionIndex()
        {
            // Match the layout emitted by GIMI by placing mod values ahead of these global settings.
            for (int index = _constantsStart; index < _constantsEnd; index++)
            {
                var assignment = StateAssignment().Match(_lines[index].Trim());
                string key = assignment.Groups[1].Value.TrimEnd();
                if (key.Equals(@"$\gimiv8\first_run", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals(@"$\global\region\regioncheck", StringComparison.OrdinalIgnoreCase))
                    return index;
            }

            return _constantsEnd;
        }

        private void ReadSnapshot(ParsedMod mod, Dictionary<string, string> values)
        {
            string? prefix = GetPrefix(mod.FolderPath);
            string path = Path.Combine(mod.FolderPath, SnapshotFileName);
            if (!File.Exists(path))
                path = Path.Combine(mod.FolderPath, "_state.txt");
            if (!File.Exists(path))
                return;

            HashSet<string>? explicitKeys = null;
            foreach (string line in File.ReadAllLines(path, Utf8))
            {
                if (!TryReadSnapshotValue(line, out var name, out var value))
                    continue;

                if (name.StartsWith(@"$\"))
                {
                    explicitKeys ??= GetUnsharedKeys(mod.FolderPath);
                    if (explicitKeys.Contains(name))
                        values[name.ToLowerInvariant()] = value;
                }
                else if (prefix is not null)
                {
                    values[(prefix + name).ToLowerInvariant()] = value;
                }
            }
        }

        private HashSet<string> GetUnsharedKeys(string folderPath) =>
            new(TryFileOperation(() => _explicitNamespaces.GetUnsharedPersistedKeys(folderPath)) ?? [],
                StringComparer.OrdinalIgnoreCase);
    }

    private static bool TryReadSnapshotValue(string line, out string name, out string value)
    {
        int equals = line.IndexOf('=');
        name = equals < 0 ? "" : line[..equals].Trim();
        value = equals < 0 ? "" : line[(equals + 1)..].Split(';', 2)[0].Trim();
        string variablePath = name.StartsWith(@"$\") ? name[2..] : name;
        return VariableName().IsMatch(variablePath) && NumericValue().IsMatch(value);
    }

    private static T? TryFileOperation<T>(Func<T?> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            Trace.TraceWarning($"Could not persist in-game mod toggles: {ex.Message}");
            return default;
        }
    }

    private static void WriteAtomic(string path, byte[] bytes, byte[]? expected = null)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (expected is not null || File.Exists(path))
            {
                if (expected is not null && !File.ReadAllBytes(path).AsSpan().SequenceEqual(expected))
                    throw new IOException("The loader changed its state file during the switch.");

                File.Replace(temporary, path, null);
            }
            else
            {
                File.Move(temporary, path);
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    [GeneratedRegex(@"^[ \t]*\[([^\]\r\n]+)\]")]
    private static partial Regex SectionHeader();

    [GeneratedRegex(@"^(?:[^\\=;:\[\]$\r\n]+\\)*[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex VariableName();

    [GeneratedRegex(@"^(.+?)=[ \t]*([+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)[ \t]*(?:;.*)?$")]
    private static partial Regex StateAssignment();

    [GeneratedRegex(@"^[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?$")]
    private static partial Regex NumericValue();
}
