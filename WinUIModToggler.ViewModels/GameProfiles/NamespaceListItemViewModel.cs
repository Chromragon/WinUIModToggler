using System;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed class NamespaceListItemViewModel
{
    // ==========================================
    // 🎨 UI Presentation & Bindable Properties
    // ==========================================
    public string RoutingKeyword { get; }
    public int SectionsCount { get; }
    public int DimensionsCount { get; }
    public string Summary => $"{SectionsCount} sections · {DimensionsCount} dimensions";

    // ==========================================
    // ⚡ Actions
    // ==========================================
    public Action DeleteNamespace { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public NamespaceListItemViewModel(
        string routingKeyword,
        int sectionsCount,
        int dimensionsCount,
        Action<string>? deleteNamespace = null)
    {
        RoutingKeyword = routingKeyword;
        SectionsCount = sectionsCount;
        DimensionsCount = dimensionsCount;
        DeleteNamespace = () => deleteNamespace?.Invoke(RoutingKeyword);
    }
}
