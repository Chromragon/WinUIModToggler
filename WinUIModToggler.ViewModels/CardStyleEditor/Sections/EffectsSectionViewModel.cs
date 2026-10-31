using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class EffectsSectionViewModel : ObservableObject
{
    private readonly CardRootElement _root;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial bool ShadowEnabled { get; set; }

    [ObservableProperty]
    public partial double ShadowZTranslation { get; set; } = 16;

    public EffectsSectionViewModel(
        CardRootElement root,
        Action onChanged,
        string title = "Effects")
    {
        _root = root;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        ShadowEnabled = root.ShadowEnabled;
        ShadowZTranslation = ParseZTranslation(root.ShadowTranslation, 16);
        _suppressUpdates = false;
    }

    partial void OnShadowEnabledChanged(bool value)
    {
        if (_suppressUpdates) return;
        _root.ShadowEnabled = value;
        _onChanged();
    }

    partial void OnShadowZTranslationChanged(double value)
    {
        if (_suppressUpdates) return;
        int intZ = (int)Math.Round(value);
        _root.ShadowTranslation = $"0, 0, {intZ}";
        _onChanged();
    }

    private static double ParseZTranslation(string? translationStr, double fallback = 16)
    {
        if (string.IsNullOrWhiteSpace(translationStr))
            return fallback;

        var parts = translationStr.Split(',');
        if (parts.Length == 3 &&
            double.TryParse(parts[2].Trim(), CultureInfo.InvariantCulture, out double z))
        {
            return z;
        }

        if (double.TryParse(translationStr.Trim(), CultureInfo.InvariantCulture, out double singleVal))
        {
            return singleVal;
        }

        return fallback;
    }
}
