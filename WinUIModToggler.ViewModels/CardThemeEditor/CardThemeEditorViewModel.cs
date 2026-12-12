using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.ViewModels.CardThemeEditor;

public sealed partial class CardThemeEditorViewModel : ObservableObject
{
    private readonly AppRuntimeContext _runtime;
    private string _savedSnapshot = string.Empty;

    public CardTheme CurrentStyle { get; private set; } = null!;

    public ObservableCollection<CardLayerTreeItemViewModel> RootNodes { get; } = [];
    public ObservableCollection<CardAssetItemViewModel> Assets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(TitleBarTitle))]
    public partial bool HasUnsavedChanges { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(TitleBarTitle))]
    public partial string StyleDisplayName { get; set; } = "Default";

    public string TitleBarTitle => HasUnsavedChanges
        ? $"{StyleDisplayName} *"
        : StyleDisplayName;

    public string WindowTitle => HasUnsavedChanges
        ? $"{StyleDisplayName} • Card Theme Editor *"
        : $"{StyleDisplayName} • Card Theme Editor";

    public event Action? StyleChanged;

    public CardThemeEditorViewModel(AppRuntimeContext runtime, string? themeId = null)
    {
        _runtime = runtime;
        LoadStyle(themeId);
    }

    public void LoadStyle(string? themeId = null)
    {
        CurrentStyle = _runtime.LoadCardThemeForEditing(themeId);
        StyleDisplayName = CurrentStyle.DisplayName;

        RootNodes.Clear();
        var root = new CardLayerTreeItemViewModel(CurrentStyle.Root, NotifyElementModified, defaultExpanded: true);
        NormalizeAndSyncRoot(root);
        root.IsExpanded = true;
        foreach (var child in root.Children)
        {
            child.IsExpanded = false;
        }

        RootNodes.Add(root);

        RefreshAssetsList();
        _savedSnapshot = _runtime.SerializeCardThemeSnapshot(CurrentStyle);
        HasUnsavedChanges = false;
    }

    public void SyncDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return;

        CurrentStyle.DisplayName = displayName;
        StyleDisplayName = displayName;
    }

    public void SaveStyle()
    {
        _runtime.SaveCardTheme(CurrentStyle);
        StyleDisplayName = CurrentStyle.DisplayName;
        _savedSnapshot = _runtime.SerializeCardThemeSnapshot(CurrentStyle);
        HasUnsavedChanges = false;
    }

    public void NotifyElementModified()
    {
        if (RootNodes.Count > 0)
        {
            RefreshTreeNodesRecursive(RootNodes[0]);
        }

        UpdateHasUnsavedChanges();
        StyleChanged?.Invoke();
    }

    private void UpdateHasUnsavedChanges()
    {
        HasUnsavedChanges = !string.Equals(
            _runtime.SerializeCardThemeSnapshot(CurrentStyle),
            _savedSnapshot,
            StringComparison.Ordinal);
    }

    private static void RefreshTreeNodesRecursive(CardLayerTreeItemViewModel node)
    {
        node.RefreshMetadataFromModel();
        foreach (var child in node.Children)
        {
            RefreshTreeNodesRecursive(child);
        }
    }

    public CardLayerTreeItemViewModel AddChildElement(
        CardLayerTreeItemViewModel targetContainer,
        CardElementType elementType)
    {
        CardLayerTreeItemViewModel parentNode = targetContainer.Model.CanHaveChildren
            ? targetContainer
            : (targetContainer.Parent ?? RootNodes[0]);

        CardElementDefinition newModel = elementType switch
        {
            CardElementType.HStack => new CardStackElement(CardStackOrientation.Horizontal),
            CardElementType.VStack => new CardStackElement(CardStackOrientation.Vertical),
            CardElementType.Frame => new CardStackElement(CardStackOrientation.Frame),
            CardElementType.Label => new CardLabelElement
            {
                DisplayName = "Text Label",
                BindingSource = CardLabelBindingSource.LiteralText,
                LiteralText = "New Label"
            },
            CardElementType.Image => new CardImageElement
            {
                DisplayName = "Image",
                Width = 48,
                Height = 48
            },
            CardElementType.Icon => new CardIconElement(),
            _ => new CardLabelElement()
        };

        int index = parentNode.Children.Count;
        while (index > 0 && parentNode.Children[index - 1].IsPinned)
            index--;

        var newTreeVm = new CardLayerTreeItemViewModel(newModel, NotifyElementModified, parentNode);
        parentNode.Model.Children.Insert(index, newModel);
        parentNode.Children.Insert(index, newTreeVm);
        parentNode.IsExpanded = true;

        NotifyElementModified();
        return newTreeVm;
    }

    public CardLayerTreeItemViewModel? DuplicateElement(CardLayerTreeItemViewModel node)
    {
        if (node.IsRoot || node.Model.IsSystemElement)
            return null;

        var parentNode = node.Parent ?? RootNodes[0];
        var clonedModel = node.Model.DeepClone(generateNewIds: true);
        RemoveSystemDescendants(clonedModel);

        int existingIndex = parentNode.Children.IndexOf(node);
        int insertIndex = existingIndex >= 0 ? existingIndex + 1 : parentNode.Children.Count;

        if (insertIndex <= parentNode.Model.Children.Count)
            parentNode.Model.Children.Insert(insertIndex, clonedModel);
        else
            parentNode.Model.Children.Add(clonedModel);

        var clonedTreeVm = new CardLayerTreeItemViewModel(clonedModel, NotifyElementModified, parentNode, defaultExpanded: true)
        {
            IsExpanded = false
        };
        if (insertIndex <= parentNode.Children.Count)
            parentNode.Children.Insert(insertIndex, clonedTreeVm);
        else
            parentNode.Children.Add(clonedTreeVm);

        NotifyElementModified();
        return clonedTreeVm;
    }

    private static void RemoveSystemDescendants(CardElementDefinition layer)
    {
        layer.Children.RemoveAll(child => child.IsSystemElement);
        foreach (var child in layer.Children)
            RemoveSystemDescendants(child);
    }

    public CardLayerTreeItemViewModel? WrapElementInStack(CardLayerTreeItemViewModel node, CardStackOrientation orientation)
    {
        if (node.IsRoot || node.Model.IsSystemElement)
            return null;

        var parentNode = node.Parent ?? RootNodes[0];
        int existingIndexInVm = parentNode.Children.IndexOf(node);
        int existingIndexInModel = parentNode.Model.Children.IndexOf(node.Model);

        if (existingIndexInModel < 0)
            return null;

        string stackName = orientation switch
        {
            CardStackOrientation.Horizontal => "Horizontal Stack",
            CardStackOrientation.Frame => "Frame",
            _ => "Vertical Stack"
        };
        var newStack = new CardStackElement(orientation, stackName)
        {
            Spacing = 4.0,
            HorizontalAlignment = orientation == CardStackOrientation.Horizontal
                ? CardHorizontalAlignment.Left
                : CardHorizontalAlignment.Stretch
        };

        // 1. Remove from parent model, place inside newStack, and insert newStack at same position
        parentNode.Model.Children.RemoveAt(existingIndexInModel);
        newStack.Children.Add(node.Model);
        parentNode.Model.Children.Insert(existingIndexInModel, newStack);

        // 2. Remove from parent VM children, and wrap in new VM
        var newStackVm = new CardLayerTreeItemViewModel(newStack, NotifyElementModified, parentNode);
        newStackVm.Children.Clear(); // Discard the auto-generated child VM so we can reuse the existing node instance
        if (existingIndexInVm >= 0)
        {
            parentNode.Children.RemoveAt(existingIndexInVm);
            parentNode.Children.Insert(existingIndexInVm, newStackVm);
        }
        else
        {
            parentNode.Children.Add(newStackVm);
        }

        // 3. Re-parent node to the new stack VM
        node.Parent = newStackVm;
        newStackVm.Children.Add(node);
        newStackVm.IsExpanded = true;
        parentNode.IsExpanded = true;

        NotifyElementModified();
        return newStackVm;
    }

    public static IEnumerable<CardLayerTreeItemViewModel> SystemDescendants(CardLayerTreeItemViewModel node)
    {
        foreach (var child in node.Children)
        {
            if (child.Model.IsSystemElement)
                yield return child;
            else
                foreach (var descendant in SystemDescendants(child))
                    yield return descendant;
        }
    }

    public void DeleteElement(CardLayerTreeItemViewModel node)
    {
        if (node.IsRoot || node.Model.IsSystemElement || node.Parent is not { } parent)
            return;

        var root = RootNodes[0];
        var branch = node;
        while (branch.Parent is { } ancestor && ancestor != root)
            branch = ancestor;

        // Preserve the branch's paint order. A rescued preview must stay behind the navigation buttons.
        int index = root.Children.IndexOf(branch);
        if (index < 0 || !parent.Children.Contains(node))
            return;

        var preserved = SystemDescendants(node).ToList();
        parent.Children.Remove(node);
        parent.Model.Children.Remove(node.Model);
        foreach (var layer in preserved)
        {
            layer.Parent!.Children.Remove(layer);
            layer.Parent.Model.Children.Remove(layer.Model);
            layer.Parent = root;
            root.Children.Insert(index, layer);
            root.Model.Children.Insert(index++, layer.Model);
        }

        NotifyElementModified();
    }

    /// <summary>
    /// Enforces that Root stays the sole top-level node and that leaf elements do not retain dropped children,
    /// then synchronizes the TreeView hierarchy back into the semantic CardTheme domain model.
    /// </summary>
    public void EnforceAndSyncTreeHierarchy()
    {
        if (RootNodes.Count == 0)
            return;

        // 1. Find the true Root node
        var rootNode = RootNodes.FirstOrDefault(n => n.IsRoot);
        if (rootNode is null)
            return;

        // 2. If any nodes were dropped at the top level (above or below Root), move them inside Root
        if (RootNodes.Count > 1)
        {
            var strayTopNodes = RootNodes.Where(n => !ReferenceEquals(n, rootNode)).ToList();
            int rootIndex = RootNodes.IndexOf(rootNode);

            foreach (var stray in strayTopNodes)
            {
                int strayIndex = RootNodes.IndexOf(stray);
                RootNodes.Remove(stray);
                stray.Parent = rootNode;

                // If dropped above root, place at start of root's children; otherwise at end
                if (strayIndex < rootIndex)
                {
                    rootNode.Children.Insert(0, stray);
                }
                else
                {
                    rootNode.Children.Add(stray);
                }
            }
        }

        NormalizeAndSyncRoot(rootNode);
        UpdateHasUnsavedChanges();
        StyleChanged?.Invoke();
    }

    private static void NormalizeAndSyncRoot(CardLayerTreeItemViewModel root)
    {
        NormalizeNodeChildrenRecursive(root, root);

        // Keep editable layers in their existing order, including a FlipView dropped at the root.
        var pinned = root.Children.Where(child => child.IsPinned)
            .OrderBy(child => child.Model.ElementType switch
            {
                CardElementType.ActiveBorder => 0,
                CardElementType.PrevButton => 1,
                _ => 2
            }).ToArray();

        for (int i = pinned.Length - 1; i >= 0; i--)
        {
            int target = root.Children.Count - pinned.Length + i;
            if (root.Children[target] == pinned[i])
                continue;

            root.Children.Remove(pinned[i]);
            root.Children.Insert(target, pinned[i]);
        }

        SyncModelChildrenRecursive(root);
    }

    private static void NormalizeNodeChildrenRecursive(
        CardLayerTreeItemViewModel parent,
        CardLayerTreeItemViewModel rootNode)
    {
        for (int i = 0; i < parent.Children.Count; i++)
        {
            var child = parent.Children[i];
            child.Parent = parent;

            if (!ReferenceEquals(parent, rootNode) && child.IsPinned)
            {
                parent.Children.RemoveAt(i);
                child.Parent = rootNode;
                rootNode.Children.Add(child);
                i--;
                continue;
            }

            if (!child.Model.CanHaveChildren && child.Children.Count > 0)
            {
                // Move any accidentally dropped grandchildren out to become siblings after 'child'
                var misplaced = child.Children.ToList();
                child.Children.Clear();

                int insertPos = i + 1;
                foreach (var item in misplaced)
                {
                    item.Parent = parent;
                    parent.Children.Insert(insertPos++, item);
                }
            }

            NormalizeNodeChildrenRecursive(child, rootNode);
        }
    }

    private static void SyncModelChildrenRecursive(CardLayerTreeItemViewModel node)
    {
        node.Model.Children.Clear();
        foreach (var childVm in node.Children)
        {
            childVm.Parent = node;
            node.Model.Children.Add(childVm.Model);
            SyncModelChildrenRecursive(childVm);
        }
    }

    public void ImportAsset(string filePath)
    {
        _runtime.ImportCardThemeAsset(CurrentStyle, filePath);
        RefreshAssetsList();
        StyleChanged?.Invoke();
    }

    public void DeleteAsset(string fileName)
    {
        _runtime.DeleteCardThemeAsset(CurrentStyle, fileName);
        RefreshAssetsList();
        StyleChanged?.Invoke();
    }

    private void RefreshAssetsList()
    {
        var files = CurrentStyle.AssetFiles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = Assets.Count - 1; index >= 0; index--)
        {
            if (!files.Contains(Assets[index].FileName))
                Assets.RemoveAt(index);
        }

        foreach (var asset in Assets)
            files.Remove(asset.FileName);

        foreach (var file in CurrentStyle.AssetFiles)
        {
            if (files.Remove(file))
                Assets.Add(new CardAssetItemViewModel(file, DeleteAsset));
        }
    }
}
