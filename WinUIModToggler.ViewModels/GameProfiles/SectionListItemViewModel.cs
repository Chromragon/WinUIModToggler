using System;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed class SectionListItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string SectionKey { get; }
    public string DisplayName { get; }
    public string? IconPath { get; }
    public int TargetsCount { get; }
    public string Summary => TargetsCount == 1 ? "1 target" : $"{TargetsCount} targets";

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action DeleteSection { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public SectionListItemViewModel(
        string sectionKey,
        string displayName,
        string? iconPath,
        int targetsCount,
        Action<string>? deleteSection = null)
    {
        SectionKey = sectionKey;
        DisplayName = displayName;
        IconPath = iconPath;
        TargetsCount = targetsCount;
        DeleteSection = () => deleteSection?.Invoke(SectionKey);
    }
}
