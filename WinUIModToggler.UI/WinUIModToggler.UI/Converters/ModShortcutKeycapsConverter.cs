using Microsoft.UI.Xaml.Data;
using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using WinUIModToggler.UI.Views.Controls.Common;

namespace WinUIModToggler.UI.Converters;

public sealed partial class ModShortcutKeycapsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is string binding && !string.IsNullOrWhiteSpace(binding)
            ? binding.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(DescribeKey).ToArray()
            : Array.Empty<KbdKey>();

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();

    private static KbdKey DescribeKey(string token)
    {
        string name = token.ToUpperInvariant();
        bool excluded = name.StartsWith("NO_", StringComparison.Ordinal);
        if (excluded)
            name = name[3..];

        if (name.StartsWith("VK_", StringComparison.Ordinal))
            name = name[3..];

        if (!excluded)
        {
            switch (name)
            {
                case "WIN" or "WINDOWS":
                    return new("Windows", ShowWindowsLogo: true);
                case "LWIN" or "0X5B":
                    return new("Left Windows", ShowWindowsLogo: true, Caption: "L");
                case "RWIN" or "0X5C":
                    return new("Right Windows", ShowWindowsLogo: true, Caption: "R");
            }
        }

        string label = GetLabel(name, excluded ? token[3..] : token);
        return new(excluded ? $"No {label}" : label);
    }

    private static string GetLabel(string name, string fallback) => name switch
    {
        "CONTROL" or "CTRL" or "0X11" => "Ctrl",
        "LCONTROL" or "LCTRL" or "0XA2" => "Left Ctrl",
        "RCONTROL" or "RCTRL" or "0XA3" => "Right Ctrl",
        "SHIFT" or "0X10" => "Shift",
        "LSHIFT" or "0XA0" => "Left Shift",
        "RSHIFT" or "0XA1" => "Right Shift",
        "MENU" or "ALT" or "0X12" => "Alt",
        "LMENU" or "LALT" or "0XA4" => "Left Alt",
        "RMENU" or "RALT" or "0XA5" => "Right Alt",
        "WIN" or "WINDOWS" => "Win",
        "LWIN" or "0X5B" => "Left Win",
        "RWIN" or "0X5C" => "Right Win",
        "MODIFIERS" => "modifiers",
        "SPACE" or "0X20" => "Space",
        "RETURN" or "ENTER" or "0X0D" => "Enter",
        "BACK" or "BACKSPACE" or "0X08" => "Backspace",
        "TAB" or "0X09" => "Tab",
        "ESCAPE" or "ESC" or "0X1B" => "Esc",
        "CAPITAL" or "CAPSLOCK" or "0X14" => "Caps Lock",
        "LEFT" or "0X25" => "Left",
        "UP" or "0X26" => "Up",
        "RIGHT" or "0X27" => "Right",
        "DOWN" or "0X28" => "Down",
        "HOME" or "0X24" => "Home",
        "END" or "0X23" => "End",
        "PRIOR" or "PAGE_UP" or "0X21" => "Page Up",
        "NEXT" or "PAGE_DOWN" or "0X22" => "Page Down",
        "INSERT" or "0X2D" => "Insert",
        "DELETE" or "0X2E" => "Delete",
        "LBUTTON" or "0X01" => "Left Click",
        "RBUTTON" or "0X02" => "Right Click",
        "MBUTTON" or "0X04" => "Middle Click",
        "OEM_1" => CharacterFor(0xBA, fallback),
        "OEM_PLUS" => CharacterFor(0xBB, fallback),
        "OEM_COMMA" => CharacterFor(0xBC, fallback),
        "OEM_MINUS" => CharacterFor(0xBD, fallback),
        "OEM_PERIOD" => CharacterFor(0xBE, fallback),
        "OEM_2" => CharacterFor(0xBF, fallback),
        "OEM_3" => CharacterFor(0xC0, fallback),
        "OEM_4" => CharacterFor(0xDB, fallback),
        "OEM_5" => CharacterFor(0xDC, fallback),
        "OEM_6" => CharacterFor(0xDD, fallback),
        "OEM_7" => CharacterFor(0xDE, fallback),
        "OEM_8" => CharacterFor(0xDF, fallback),
        "OEM_102" => CharacterFor(0xE2, fallback),
        _ => GetNumberedKeyLabel(name, fallback)
    };

    private static string GetNumberedKeyLabel(string name, string fallback)
    {
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
            return name;

        if (name.StartsWith('F') && int.TryParse(name.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int functionKey)
            && functionKey is >= 1 and <= 24)
        {
            return name;
        }

        if (name.Length == 7 && name.StartsWith("NUMPAD", StringComparison.Ordinal) && char.IsAsciiDigit(name[6]))
            return $"Numpad {name[6]}";

        if (!name.StartsWith("0X", StringComparison.Ordinal)
            || !uint.TryParse(name.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint virtualKey))
        {
            return fallback;
        }

        return virtualKey switch
        {
            >= 0x60 and <= 0x69 => $"Numpad {virtualKey - 0x60}",
            >= 0x70 and <= 0x87 => $"F{virtualKey - 0x6F}",
            >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
            >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2 => CharacterFor(virtualKey, fallback),
            _ => fallback
        };
    }

    private static string CharacterFor(uint virtualKey, string fallback)
    {
        const uint mapVirtualKeyToCharacter = 2;
        char character = (char)(MapVirtualKey(virtualKey, mapVirtualKeyToCharacter) & 0xFFFF);
        return char.IsControl(character) || char.IsWhiteSpace(character) ? fallback : character.ToString();
    }

    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static partial uint MapVirtualKey(uint virtualKey, uint mapType);
}
