using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class TypographySectionViewModel : ObservableObject
{
    private readonly CardLabelElement _label;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    public ObservableCollection<string> AvailableFonts { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLiteralText))]
    public partial int BindingSourceIndex { get; set; }

    public bool IsLiteralText => BindingSourceIndex == (int)CardLabelBindingSource.LiteralText;

    [ObservableProperty]
    public partial string LiteralText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FontFamily { get; set; } = "Segoe UI";

    [ObservableProperty]
    public partial double FontSize { get; set; } = 14.0;

    [ObservableProperty]
    public partial bool IsBold { get; set; }

    [ObservableProperty]
    public partial bool IsItalic { get; set; }

    [ObservableProperty]
    public partial bool EnableCharacterEllipsis { get; set; }

    [ObservableProperty]
    public partial int TextLineBoundsIndex { get; set; }

    public TypographySectionViewModel(
        CardLabelElement label,
        IEnumerable<string>? customFontKeys,
        Action onChanged,
        string title = "Typography")
    {
        _label = label;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        var fonts = new List<string> { "Segoe UI", "Segoe UI Variable", "Consolas", "Arial" };
        if (customFontKeys is not null)
        {
            foreach (var key in customFontKeys)
            {
                if (!fonts.Contains(key, StringComparer.OrdinalIgnoreCase))
                    fonts.Add(key);
            }
        }
        if (!string.IsNullOrWhiteSpace(label.FontFamily) &&
            !fonts.Contains(label.FontFamily, StringComparer.OrdinalIgnoreCase))
        {
            fonts.Add(label.FontFamily);
        }

        foreach (var font in fonts)
        {
            AvailableFonts.Add(font);
        }

        _suppressUpdates = true;
        BindingSourceIndex = (int)label.BindingSource;
        LiteralText = label.LiteralText;

        string initialFont = string.IsNullOrWhiteSpace(label.FontFamily) ? "Segoe UI" : label.FontFamily;
        string? matchedFont = AvailableFonts.FirstOrDefault(f => string.Equals(f, initialFont, StringComparison.OrdinalIgnoreCase));
        FontFamily = matchedFont ?? initialFont;

        FontSize = label.FontSize;
        IsBold = label.IsBold;
        IsItalic = label.IsItalic;
        EnableCharacterEllipsis = label.EnableCharacterEllipsis;
        TextLineBoundsIndex = (int)label.TextLineBounds;
        _suppressUpdates = false;
    }

    partial void OnBindingSourceIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 6)
            return;

        _label.BindingSource = (CardLabelBindingSource)value;
        _onChanged();
    }

    partial void OnLiteralTextChanged(string value)
    {
        if (_suppressUpdates)
            return;

        _label.LiteralText = value;
        _onChanged();
    }

    partial void OnFontFamilyChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        _label.FontFamily = value.Trim();
        _onChanged();
    }

    partial void OnFontSizeChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value <= 0)
            return;

        _label.FontSize = value;
        _onChanged();
    }

    partial void OnIsBoldChanged(bool value)
    {
        if (_suppressUpdates) return;
        _label.IsBold = value;
        _onChanged();
    }

    partial void OnIsItalicChanged(bool value)
    {
        if (_suppressUpdates) return;
        _label.IsItalic = value;
        _onChanged();
    }

    partial void OnEnableCharacterEllipsisChanged(bool value)
    {
        if (_suppressUpdates) return;
        _label.EnableCharacterEllipsis = value;
        _onChanged();
    }

    partial void OnTextLineBoundsIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 3) return;
        _label.TextLineBounds = (CardTextLineBounds)value;
        _onChanged();
    }
}
