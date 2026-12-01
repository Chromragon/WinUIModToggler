using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.AppRuntime.Utilities;

internal static partial class ModKeybindFiles
{
    [GeneratedRegex(@"[^\r\n]+")]
    private static partial Regex Lines();

    public static IReadOnlyList<string> FindIniFiles(string folderPath, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folderPath) || IsReparsePoint(folderPath))
            return [];

        cancellationToken.ThrowIfCancellationRequested();

        // A merged mod can retain its original component INIs alongside the generated INI.
        const string mergedIniName = "merged.ini";
        string mergedIniPath = Path.Combine(folderPath, mergedIniName);
        if (File.Exists(mergedIniPath) && !IsReparsePoint(mergedIniPath))
            return [mergedIniName];

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        };

        return Directory.EnumerateFiles(folderPath, "*.ini", options)
            .Select(file =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Path.GetRelativePath(folderPath, file);
            })
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<ModKeybind> ReadIniFile(string folderPath, string relativePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string file = GetIniPath(folderPath, relativePath);
        return new IniDocument(File.ReadAllBytes(file), cancellationToken).ReadBindings(relativePath);
    }

    public static IReadOnlyList<ModKeybind> UpdateShortcut(
        string folderPath, ModKeybind source, int? shortcutIndex, ModShortcutKind kind, string? value)
    {
        if (value is not null && GetShortcutError(value) is { } error)
            throw new ArgumentException(error, nameof(value));

        string file = GetIniPath(folderPath, source.RelativePath);
        var currentBytes = File.ReadAllBytes(file);
        var document = new IniDocument(currentBytes);
        if (!string.Equals(document.Revision, source.Revision, StringComparison.Ordinal))
            throw new IOException("This INI file changed. Reopen Mod Details before editing it.");

        var section = document.Sections.FirstOrDefault(section =>
            section.Index == source.SectionIndex && section.Name == source.SectionName)
            ?? throw new IOException("The keybind action no longer exists.");

        if (shortcutIndex is int index)
        {
            if (index < 0 || index >= section.Bindings.Count || section.Bindings[index].Kind != kind)
                throw new IOException("The shortcut no longer exists.");

            var binding = section.Bindings[index];
            if (value is null)
            {
                int end = binding.LineEnd;
                if (end < document.Text.Length)
                    end += document.LineEndingAt(end).Length;
                document.Text = document.Text.Remove(binding.LineStart, end - binding.LineStart);
            }
            else
            {
                document.Text = document.Text.Remove(binding.Offset, binding.Value.Length).Insert(binding.Offset, value.Trim());
            }
        }
        else
        {
            ArgumentNullException.ThrowIfNull(value);
            if (kind == ModShortcutKind.Back && !string.Equals(section.Type, "cycle", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Previous shortcuts are available for cycle actions.");

            int insertAt = section.Bindings.Count == 0 ? section.HeaderEnd : section.Bindings[^1].LineEnd;
            string name = kind == ModShortcutKind.Back ? "back" : "key";
            document.Text = document.Text.Insert(insertAt, $"{document.LineEndingAt(insertAt)}{name} = {value.Trim()}");
        }

        byte[] newBytes = document.Encode();
        // Parse the emitted content before changing the file and give the editor its new revision.
        var updated = new IniDocument(newBytes).ReadBindings(source.RelativePath);
        if (!newBytes.AsSpan().SequenceEqual(currentBytes))
            ReplaceFile(file, currentBytes, newBytes);

        return updated;
    }

    public static string? GetShortcutError(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Shortcut cannot be blank.";
        return value.Any(character => char.IsControl(character) && character != '\t')
            ? "Shortcut must fit on one line."
            : null;
    }

    private static string GetIniPath(string folderPath, string relativePath)
    {
        if (Path.IsPathRooted(relativePath)
            || !string.Equals(Path.GetExtension(relativePath), ".ini", StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("The shortcut source must be an INI file inside the mod folder.");
        }

        string location = folderPath;
        if (IsReparsePoint(location))
            throw new IOException("The mod folder has moved. Reopen Mod Details.");

        foreach (string part in relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new IOException("The shortcut source must be inside the mod folder.");

            location = Path.Combine(location, part);
            if (IsReparsePoint(location))
                throw new IOException("The shortcut source has moved. Reopen Mod Details.");
        }

        return location;
    }

    private static bool IsReparsePoint(string path) =>
        (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static void ReplaceFile(string path, byte[] original, byte[] replacement)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        var temporaryFile = new FileStream(temporaryPath, FileMode.CreateNew);
        try
        {
            using (temporaryFile)
                temporaryFile.Write(replacement);

            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
                throw new IOException("This INI file changed. Reopen Mod Details before editing it.");

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private sealed class IniDocument
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Encoding Utf16Le = new UnicodeEncoding(false, true, true);
        private static readonly Encoding Utf16Be = new UnicodeEncoding(true, true, true);
        private static readonly Encoding LegacySingleByte = Encoding.GetEncoding(
            Encoding.Latin1.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        private readonly Encoding _encoding;
        private readonly byte[] _preamble;

        public string Text { get; set; }
        public string Revision { get; }
        public List<IniSection> Sections { get; } = [];

        public IniDocument(byte[] bytes, CancellationToken cancellationToken = default)
        {
            Revision = Convert.ToHexString(SHA256.HashData(bytes));
            var data = bytes.AsSpan();
            _encoding = data.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? Utf8
                : data.StartsWith(Utf16Le.Preamble) ? Utf16Le
                : data.StartsWith(Utf16Be.Preamble) ? Utf16Be
                : Utf8;
            int preambleLength = _encoding == Utf8
                ? (data.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0)
                : _encoding.Preamble.Length;
            _preamble = data[..preambleLength].ToArray();
            try
            {
                Text = _encoding.GetString(data[preambleLength..]);
            }
            catch (DecoderFallbackException) when (preambleLength == 0)
            {
                // Single-byte decoding preserves legacy INI bytes on a round trip.
                _encoding = LegacySingleByte;
                Text = _encoding.GetString(data);
            }

            Parse(cancellationToken);
        }

        public IReadOnlyList<ModKeybind> ReadBindings(string path) =>
            Sections.Select(section => new ModKeybind(path, section.Index, section.Name, section.Type, section.Condition, Revision,
                    section.Bindings.Select(binding => new ModShortcut(binding.Kind, binding.Value)).ToArray()))
                .ToArray();

        public byte[] Encode()
        {
            var result = new byte[_preamble.Length + _encoding.GetByteCount(Text)];
            _preamble.CopyTo(result, 0);
            _encoding.GetBytes(Text.AsSpan(), result.AsSpan(_preamble.Length));
            return result;
        }

        public string LineEndingAt(int offset)
        {
            if (Text.AsSpan(offset).StartsWith("\r\n", StringComparison.Ordinal))
                return "\r\n";
            if (offset < Text.Length)
                return Text[offset] == '\r' ? "\r" : "\n";

            int firstBreak = Text.IndexOfAny(['\r', '\n']);
            return firstBreak >= 0 ? LineEndingAt(firstBreak) : Environment.NewLine;
        }

        private void Parse(CancellationToken cancellationToken)
        {
            IniSection? section = null;
            foreach (Match line in Lines().Matches(Text))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var trim = line.ValueSpan.Trim();
                if (trim.IsEmpty || trim[0] == ';')
                    continue;

                if (trim[0] == '[')
                {
                    section = null;
                    if (trim.StartsWith("[Key", StringComparison.OrdinalIgnoreCase) && trim[^1] == ']')
                    {
                        section = new IniSection(Sections.Count, trim[1..^1].ToString(), line.Index + line.Length);
                        Sections.Add(section);
                    }
                    continue;
                }

                int equalsAt = line.ValueSpan.IndexOf('=');
                if (section is null || equalsAt < 0)
                    continue;

                var name = line.ValueSpan[..equalsAt].Trim();
                var rawValue = line.ValueSpan[(equalsAt + 1)..];
                var bindingValue = rawValue.TrimStart();
                int start = line.Index + equalsAt + 1 + rawValue.Length - bindingValue.Length;
                string value = bindingValue.TrimEnd().ToString();
                if (value.Length == 0)
                    continue;

                if (name.Equals("key", StringComparison.OrdinalIgnoreCase))
                    section.Bindings.Add(new IniBinding(ModShortcutKind.Key, value, start, line.Index, line.Index + line.Length));
                else if (name.Equals("back", StringComparison.OrdinalIgnoreCase))
                    section.Bindings.Add(new IniBinding(ModShortcutKind.Back, value, start, line.Index, line.Index + line.Length));
                else if (name.Equals("type", StringComparison.OrdinalIgnoreCase))
                    section.Type ??= value;
                else if (name.Equals("condition", StringComparison.OrdinalIgnoreCase))
                    section.Condition ??= value;
            }
        }
    }

    private sealed class IniSection(int index, string name, int headerEnd)
    {
        public int Index { get; } = index;
        public string Name { get; } = name;
        public int HeaderEnd { get; } = headerEnd;
        public string? Type { get; set; }
        public string? Condition { get; set; }
        public List<IniBinding> Bindings { get; } = [];
    }

    private sealed record IniBinding(ModShortcutKind Kind, string Value, int Offset, int LineStart, int LineEnd);
}
