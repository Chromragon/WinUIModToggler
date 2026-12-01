using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed class ModShortcutBindingDraft : ObservableObject
{
    private const int Any = 0;
    private const int None = 1;
    private const int Custom = 2;
    private const string NoModifiers = "NO_MODIFIERS";

    private readonly string _original;
    private readonly string _initialKeys;
    private readonly int _initialMode;
    private readonly List<string> _originalConstraints = [];
    private readonly List<string> _otherConstraints = [];
    private readonly List<string> _windowsConstraints = [];

    private string _keys;
    private int _modeIndex;

    public ModShortcutBindingDraft(string original)
    {
        _original = original;

        Modifiers =
        [
            new("Ctrl", "CTRL", "CONTROL", "0X11"),
            new("Shift", "SHIFT", "0X10"),
            new("Alt", "ALT", "MENU", "0X12")
        ];
        SideModifiers =
        [
            new("Left Ctrl", "LCTRL", "LCONTROL", "LEFT_CTRL", "LEFT_CONTROL", "0XA2"),
            new("Right Ctrl", "RCTRL", "RCONTROL", "RIGHT_CTRL", "RIGHT_CONTROL", "0XA3"),
            new("Left Shift", "LSHIFT", "LEFT_SHIFT", "0XA0"),
            new("Right Shift", "RSHIFT", "RIGHT_SHIFT", "0XA1"),
            new("Left Alt", "LALT", "LMENU", "LEFT_ALT", "LEFT_MENU", "0XA4"),
            new("Right Alt", "RALT", "RMENU", "RIGHT_ALT", "RIGHT_MENU", "0XA5")
        ];

        var keys = new List<string>();
        bool hasNoModifiers = false;
        bool hasExplicitModifiers = false;
        foreach (string token in NormalizeLegacyKey(original).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals(NoModifiers, StringComparison.OrdinalIgnoreCase))
            {
                hasNoModifiers = true;
                _originalConstraints.Add(token);
                continue;
            }

            bool excluded = IsExcluded(token);
            string name = (excluded ? token[3..] : token).ToUpperInvariant();
            if (name.StartsWith("VK_", StringComparison.Ordinal))
                name = name[3..];

            var modifierChoice = Modifiers.Concat(SideModifiers).FirstOrDefault(choice => choice.Matches(name));
            if (modifierChoice is not null)
            {
                hasExplicitModifiers = true;
                modifierChoice.Load(token, excluded ? ModShortcutModifierChoice.NotHeld : ModShortcutModifierChoice.Held);
            }
            else if (IsWindowsModifier(name))
            {
                hasExplicitModifiers = true;
                _windowsConstraints.Add(token);
            }
            else if (excluded)
            {
                _otherConstraints.Add(token);
            }
            else
            {
                keys.Add(token);
                continue;
            }

            _originalConstraints.Add(token);
        }

        _keys = _initialKeys = string.Join(' ', keys);
        _modeIndex = _initialMode = hasExplicitModifiers ? Custom : hasNoModifiers ? None : Any;
        foreach (var choice in Modifiers.Concat(SideModifiers))
            choice.PropertyChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;

    public IReadOnlyList<ModShortcutModifierChoice> Modifiers { get; }
    public IReadOnlyList<ModShortcutModifierChoice> SideModifiers { get; }
    public bool IsCustom => ModeIndex == Custom;
    public string Keys => _keys;

    public int ModeIndex
    {
        get => _modeIndex;
        set
        {
            if (value is < Any or > Custom || !SetProperty(ref _modeIndex, value))
                return;

            OnPropertyChanged(nameof(IsCustom));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void RecordKeys(string keys)
    {
        if (SetProperty(ref _keys, keys, nameof(Keys)))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    internal string? GetModifierError()
    {
        if (!IsCustom)
            return null;

        for (int index = 0; index < Modifiers.Count; index++)
        {
            var family = Modifiers[index];
            int left = SideModifiers[index * 2].StateIndex;
            int right = SideModifiers[index * 2 + 1].StateIndex;
            bool eitherSideHeld = left == ModShortcutModifierChoice.Held || right == ModShortcutModifierChoice.Held;
            bool bothSidesExcluded = left == ModShortcutModifierChoice.NotHeld && right == ModShortcutModifierChoice.NotHeld;

            if ((family.StateIndex == ModShortcutModifierChoice.NotHeld && eitherSideHeld) ||
                (family.StateIndex == ModShortcutModifierChoice.Held && bothSidesExcluded))
            {
                return $"The {family.Label} requirements conflict. Check the left and right settings.";
            }
        }

        return null;
    }

    internal string ToBinding()
    {
        var choices = Modifiers.Concat(SideModifiers);
        bool modifiersUnchanged = ModeIndex == _initialMode && choices.All(choice => !choice.IsChanged);
        if (Keys == _initialKeys && modifiersUnchanged)
            return _original;

        // Preserve the original modifier rules when only the recorded keys change.
        IEnumerable<string> tokens = _originalConstraints;
        if (!modifiersUnchanged)
        {
            IEnumerable<string> modifiers = ModeIndex switch
            {
                None => [NoModifiers],
                Custom => choices.SelectMany(choice => choice.ToTokens()).Concat(_windowsConstraints),
                _ => []
            };
            tokens = modifiers.Concat(_otherConstraints);
        }

        if (Keys.Length == 0 && tokens.All(IsExcluded))
            return string.Empty;

        return string.Join(' ', tokens.Append(Keys).Where(token => token.Length > 0));
    }

    private static bool IsExcluded(string token) => token.StartsWith("NO_", StringComparison.OrdinalIgnoreCase);

    private static bool IsWindowsModifier(string name) => name is
        "WIN" or "WINDOWS" or "LWIN" or "RWIN" or "LEFT_WIN" or "RIGHT_WIN" or
        "LEFT_WINDOWS" or "RIGHT_WINDOWS" or "0X5B" or "0X5C";

    private static string NormalizeLegacyKey(string original)
    {
        // 3DMigoto accepts these aliases as single keys. A chord needs a single-token spelling.
        bool excluded = IsExcluded(original);
        string name = excluded ? original[3..] : original;
        string? key = name.ToUpperInvariant() switch
        {
            "PRNT SCRN" => "VK_SNAPSHOT",
            "NUM /" => "VK_DIVIDE",
            { Length: 5 } number when number.StartsWith("NUM ", StringComparison.Ordinal) &&
                number[4] is >= '1' and <= '9' => $"VK_NUMPAD{number[4]}",
            _ => null
        };

        return key is null ? original : excluded ? $"NO_{key}" : key;
    }
}

public sealed class ModShortcutModifierChoice(string label, string token, params string[] aliases) : ObservableObject
{
    internal const int Held = 1;
    internal const int NotHeld = 2;

    private readonly List<string> _originalTokens = [];
    private int _initialState;
    private int _stateIndex;

    public string Label { get; } = label;
    internal string Token { get; } = token;
    internal bool IsChanged => StateIndex != _initialState;

    public int StateIndex
    {
        get => _stateIndex;
        set
        {
            if (value is >= 0 and <= NotHeld)
                SetProperty(ref _stateIndex, value);
        }
    }

    internal bool Matches(string name) => name == Token || aliases.Contains(name);

    internal void Load(string original, int state)
    {
        _originalTokens.Add(original);
        _stateIndex = _initialState = state;
    }

    internal IEnumerable<string> ToTokens() => !IsChanged ? _originalTokens : StateIndex switch
    {
        Held => [Token],
        NotHeld => [$"NO_{Token}"],
        _ => []
    };
}
