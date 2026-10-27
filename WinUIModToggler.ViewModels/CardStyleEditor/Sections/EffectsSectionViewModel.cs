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
    public partial string ShadowTranslation { get; set; } = "0, 0, 16";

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
        ShadowTranslation = root.ShadowTranslation;
        _suppressUpdates = false;
    }

    partial void OnShadowEnabledChanged(bool value)
    {
        if (_suppressUpdates) return;
        _root.ShadowEnabled = value;
        _onChanged();
    }

    partial void OnShadowTranslationChanged(string value)
    {
        if (_suppressUpdates || string.IsNullOrWhiteSpace(value)) return;
        _root.ShadowTranslation = value.Trim();
        _onChanged();
    }
}
