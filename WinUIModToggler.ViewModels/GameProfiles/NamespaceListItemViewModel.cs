using System;
using System.Reactive;
using WinUIModToggler.UIPrimitives.Forms;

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
    public FormGroup<RenameNamespaceFields, Unit> RenameForm { get; }

    // ==========================================
    // 🏗️ Lifecycle Constructor & Initialization
    // ==========================================
    public NamespaceListItemViewModel(
        string routingKeyword,
        int sectionsCount,
        int dimensionsCount,
        FormGroup<RenameNamespaceFields, Unit> renameForm,
        Action<string>? deleteNamespace = null)
    {
        RoutingKeyword = routingKeyword;
        SectionsCount = sectionsCount;
        DimensionsCount = dimensionsCount;
        RenameForm = renameForm;
        DeleteNamespace = () => deleteNamespace?.Invoke(RoutingKeyword);
    }
}
