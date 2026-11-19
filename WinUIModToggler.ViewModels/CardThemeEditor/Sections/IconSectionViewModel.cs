using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class IconSectionViewModel : ObservableObject
{
    private readonly CardIconElement _icon;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial string Glyph { get; set; } = "\uE711";

    [ObservableProperty]
    public partial double FontSize { get; set; } = 16.0;

    public IconSectionViewModel(
        CardIconElement icon,
        Action onChanged,
        string title = "Icon")
    {
        _icon = icon;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        Glyph = icon.Glyph;
        FontSize = icon.FontSize;
        _suppressUpdates = false;
    }

    partial void OnGlyphChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value))
            return;

        _icon.Glyph = value;
        _onChanged();
    }

    partial void OnFontSizeChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value <= 0)
            return;

        _icon.FontSize = value;
        _onChanged();
    }
}
