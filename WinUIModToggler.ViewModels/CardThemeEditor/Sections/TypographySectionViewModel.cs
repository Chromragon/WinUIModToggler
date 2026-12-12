using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class TypographySectionViewModel : ObservableObject
{
    private static readonly CardLabelFontWeight[] FontWeights = Enum.GetValues<CardLabelFontWeight>();
    private readonly (CardLabelBindingSource Source, string Label)[] _bindingSources;
    private readonly CardLabelElement _label;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public IReadOnlyList<string> BindingSourceLabels { get; }
    public IReadOnlyList<string> FontWeightLabels { get; } = FontWeights.Select(weight => weight.ToString()).ToArray();

    public ObservableCollection<string> AvailableFonts { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLiteralText))]
    public partial int BindingSourceIndex { get; set; }

    public bool IsLiteralText => BindingSourceIndex == 0;

    [ObservableProperty]
    public partial string LiteralText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FontFamily { get; set; } = "Segoe UI";

    [ObservableProperty]
    public partial double FontSize { get; set; } = 14.0;

    [ObservableProperty]
    public partial int FontWeightIndex { get; set; }

    [ObservableProperty]
    public partial bool IsItalic { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCharacterLimit))]
    [NotifyPropertyChangedFor(nameof(ShowFitWidthWarning))]
    public partial int TruncationIndex { get; set; }

    [ObservableProperty]
    public partial double MaxCharacters { get; set; } = CardLabelElement.DefaultMaxCharacters;

    public bool IsInsideScaleToFitStack { get; init; }
    public bool ShowCharacterLimit => TruncationIndex == (int)CardLabelTruncation.CharacterLimit;
    public bool ShowFitWidthWarning => TruncationIndex == (int)CardLabelTruncation.FitWidth &&
        IsInsideScaleToFitStack && !_label.Width.HasValue;

    internal void RefreshWidthConstraint() => OnPropertyChanged(nameof(ShowFitWidthWarning));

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

        _bindingSources =
        [
            (CardLabelBindingSource.LiteralText, "Literal Text"),
            (CardLabelBindingSource.ModName, "Mod Name"),
            (CardLabelBindingSource.TargetDisplayName, "Target"),
            (CardLabelBindingSource.Author, "Author"),
            (CardLabelBindingSource.Namespace, "Namespace"),
            (CardLabelBindingSource.Version, "Version")
        ];
        if (label.BindingSource == CardLabelBindingSource.ModNameTruncated)
            _bindingSources = [.. _bindingSources, (CardLabelBindingSource.ModNameTruncated, "Mod Name (Truncated, legacy)")];
        BindingSourceLabels = _bindingSources.Select(option => option.Label).ToArray();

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
        BindingSourceIndex = Array.FindIndex(_bindingSources, option => option.Source == label.BindingSource);
        LiteralText = label.LiteralText;

        string initialFont = string.IsNullOrWhiteSpace(label.FontFamily) ? "Segoe UI" : label.FontFamily;
        string? matchedFont = AvailableFonts.FirstOrDefault(f => string.Equals(f, initialFont, StringComparison.OrdinalIgnoreCase));
        FontFamily = matchedFont ?? initialFont;

        FontSize = label.FontSize;
        FontWeightIndex = Array.IndexOf(FontWeights, label.EffectiveFontWeight);
        IsItalic = label.IsItalic;
        TruncationIndex = (int)label.EffectiveTruncation;
        MaxCharacters = label.EffectiveMaxCharacters;
        TextLineBoundsIndex = (int)label.TextLineBounds;
        _suppressUpdates = false;
    }

    partial void OnBindingSourceIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value >= _bindingSources.Length)
            return;

        _label.BindingSource = _bindingSources[value].Source;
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

    partial void OnFontWeightIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value >= FontWeights.Length)
            return;

        _label.FontWeight = FontWeights[value];
        _label.IsBold = FontWeights[value] >= CardLabelFontWeight.Bold;
        _onChanged();
    }

    partial void OnIsItalicChanged(bool value)
    {
        if (_suppressUpdates) return;
        _label.IsItalic = value;
        _onChanged();
    }

    partial void OnTruncationIndexChanged(int value)
    {
        if (_suppressUpdates || !Enum.IsDefined((CardLabelTruncation)value))
            return;

        _label.Truncation = (CardLabelTruncation)value;
        _label.EnableCharacterEllipsis = _label.Truncation == CardLabelTruncation.FitWidth;
        _onChanged();
    }

    partial void OnMaxCharactersChanged(double value)
    {
        if (_suppressUpdates || !double.IsFinite(value) || value < 1 || value > int.MaxValue)
            return;

        _label.MaxCharacters = (int)Math.Round(value);
        _onChanged();
    }

    partial void OnTextLineBoundsIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > 3) return;
        _label.TextLineBounds = (CardTextLineBounds)value;
        _onChanged();
    }
}
