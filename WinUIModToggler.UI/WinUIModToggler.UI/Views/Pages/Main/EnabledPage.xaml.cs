using System;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;

namespace WinUIModToggler.UI.Views.Pages.Main;

#region Wrapper ViewModel for TreeView

public partial class TreeItemViewModel : ObservableObject
{
    public CardElementModel Model { get; }

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string IconGlyph { get; set; } = "\uE713";

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public ObservableCollection<TreeItemViewModel> Children { get; } = new();

    public TreeItemViewModel(CardElementModel model, bool defaultExpanded = true)
    {
        Model = model;
        DisplayName = model.DisplayName;
        IconGlyph = ResolveIconGlyph(model.Type);
        IsExpanded = defaultExpanded;

        // Keep DisplayName in sync if the model updates
        model.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(CardElementModel.DisplayName))
            {
                DisplayName = model.DisplayName;
            }
        };

        // Recursively build tree wrapper items
        foreach (var child in model.Children)
        {
            Children.Add(new TreeItemViewModel(child, defaultExpanded));
        }
    }

    private static string ResolveIconGlyph(CardElementType type) => type switch
    {
        CardElementType.Root => "\uE8FF",
        CardElementType.HStack or CardElementType.VStack => "\uE8B7",
        CardElementType.Label => "\uE8C9",
        CardElementType.Image => "\uEB9F",
        _ => "\uE713"
    };
}

#endregion

#region Page Implementation

public sealed partial class EnabledPage : Page
{
    public RootElementModel RootModel { get; private set; } = null!;
    public ObservableCollection<TreeItemViewModel> RootNodes { get; } = new();

    public EnabledPage()
    {
        this.InitializeComponent();
        InitializeSandboxTree();
    }

    private void InitializeSandboxTree()
    {
        // 1. Build underlying domain model hierarchy
        RootModel = new RootElementModel();

        var flipView = new SystemElementModel(CardElementType.FlipView, "FlipView (Preview)") { Parent = RootModel };

        // Overlay Container as StackElementModel (VStack)
        var overlay = new StackElementModel(CardElementType.VStack)
        {
            DisplayName = "Overlay Container",
            Parent = RootModel
        };

        var activeBorder = new SystemElementModel(CardElementType.ActiveBorder, "Active Border") { Parent = RootModel };

        var hstack = new StackElementModel(CardElementType.HStack) { Parent = overlay };
        var modNameLabel = new LabelElementModel { DisplayName = "Mod Name Label", Text = "{ModName}", Parent = hstack };

        hstack.Children.Add(modNameLabel);
        overlay.Children.Add(hstack);

        RootModel.Children.Add(flipView);
        RootModel.Children.Add(overlay);
        RootModel.Children.Add(activeBorder);

        // 2. Wrap root model in concrete UI TreeItemViewModel
        RootNodes.Clear();
        RootNodes.Add(new TreeItemViewModel(RootModel));
    }

    private void ElementTreeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
    {
        if (TryExtractModel(sender.SelectedItem, out var selectedElement))
        {
            NavigateToPropertiesPage(selectedElement);
        }
    }

    private void ElementTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (TryExtractModel(args.InvokedItem, out var selectedElement))
        {
            NavigateToPropertiesPage(selectedElement);
        }
    }

    private bool TryExtractModel(object? item, out CardElementModel model)
    {
        switch (item)
        {
            case TreeItemViewModel treeItemVm:
                model = treeItemVm.Model;
                return true;
            case TreeViewNode { Content: TreeItemViewModel nodeVm }:
                model = nodeVm.Model;
                return true;
            case TreeViewItem { DataContext: TreeItemViewModel itemVm }:
                model = itemVm.Model;
                return true;
            default:
                model = null!;
                return false;
        }
    }

    private void NavigateToPropertiesPage(CardElementModel element)
    {
        if (element == null) return;

        Type pageType = element.Type switch
        {
            CardElementType.Root => typeof(RootPropertiesPage),
            CardElementType.HStack or CardElementType.VStack => typeof(StackPropertiesPage),
            CardElementType.Label => typeof(LabelPropertiesPage),
            _ => typeof(DefaultPropertiesPage)
        };

        PropertyFrame.Navigate(
            pageType,
            element
        );
    }

    private void AddHStack_Click(object sender, RoutedEventArgs e) => AddElementToSelectedContainer(new StackElementModel(CardElementType.HStack));
    private void AddVStack_Click(object sender, RoutedEventArgs e) => AddElementToSelectedContainer(new StackElementModel(CardElementType.VStack));
    private void AddLabel_Click(object sender, RoutedEventArgs e) => AddElementToSelectedContainer(new LabelElementModel());

    private void AddElementToSelectedContainer(CardElementModel newElement)
    {
        TreeItemViewModel? targetTreeItem = ElementTreeView.SelectedItem switch
        {
            TreeItemViewModel vm => vm,
            TreeViewNode { Content: TreeItemViewModel nodeVm } => nodeVm,
            _ => RootNodes.Count > 0 ? RootNodes[0] : null
        };

        if (targetTreeItem == null) return;

        CardElementModel parentModel = targetTreeItem.Model.CanHaveChildren
            ? targetTreeItem.Model
            : RootModel;

        TreeItemViewModel parentTreeItem = targetTreeItem.Model.CanHaveChildren
            ? targetTreeItem
            : RootNodes[0];

        // Update underlying domain model
        newElement.Parent = parentModel;
        parentModel.Children.Add(newElement);

        // Update UI tree structure
        var newTreeVm = new TreeItemViewModel(newElement);
        parentTreeItem.Children.Add(newTreeVm);
        parentTreeItem.IsExpanded = true;
    }
}

public sealed class DefaultPropertiesPage : Page { }

#endregion

#region Enums & Structural Types

public enum CardElementType
{
    Root,
    FlipView,
    Placeholder,
    PrevButton,
    NextButton,
    ActiveBorder,
    HStack,
    VStack,
    Label,
    Image,
    Icon
}

public enum StackOrientation
{
    Horizontal,
    Vertical
}

public record struct ElementMargin(double Left, double Top, double Right, double Bottom);
public record struct ElementPadding(double Left, double Top, double Right, double Bottom);

public enum ElementHorizontalAlignment { Left, Center, Right, Stretch }
public enum ElementVerticalAlignment { Top, Center, Bottom, Stretch }

#endregion

#region Element Models

[JsonDerivedType(typeof(RootElementModel), typeDiscriminator: "root")]
[JsonDerivedType(typeof(StackElementModel), typeDiscriminator: "stack")]
[JsonDerivedType(typeof(LabelElementModel), typeDiscriminator: "label")]
[JsonDerivedType(typeof(SystemElementModel), typeDiscriminator: "system")]
public abstract partial class CardElementModel : ObservableObject
{
    [ObservableProperty]
    public partial string Id { get; set; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial CardElementType Type { get; set; }

    [ObservableProperty]
    public partial bool IsSystemElement { get; set; }

    [ObservableProperty]
    public partial bool CanHaveChildren { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; } = true;

    [ObservableProperty]
    public partial double Width { get; set; } = double.NaN;

    [ObservableProperty]
    public partial double Height { get; set; } = double.NaN;

    [ObservableProperty]
    public partial ElementMargin Margin { get; set; } = new();

    [ObservableProperty]
    public partial ElementHorizontalAlignment HorizontalAlignment { get; set; } = ElementHorizontalAlignment.Stretch;

    [ObservableProperty]
    public partial ElementVerticalAlignment VerticalAlignment { get; set; } = ElementVerticalAlignment.Stretch;

    public ObservableCollection<CardElementModel> Children { get; set; } = new();

    [JsonIgnore]
    public CardElementModel? Parent { get; set; }
}

public partial class StackElementModel : CardElementModel
{
    [ObservableProperty]
    public partial StackOrientation Orientation { get; set; } = StackOrientation.Vertical;

    [ObservableProperty]
    public partial double Spacing { get; set; } = 4.0;

    [ObservableProperty]
    public partial ElementPadding Padding { get; set; } = new();

    [ObservableProperty]
    public partial string? BackgroundColorHex { get; set; }

    [ObservableProperty]
    public partial double CornerRadius { get; set; } = 0.0;

    public StackElementModel(CardElementType stackType)
    {
        Type = stackType is CardElementType.HStack or CardElementType.VStack
            ? stackType
            : CardElementType.VStack;

        Orientation = Type == CardElementType.HStack ? StackOrientation.Horizontal : StackOrientation.Vertical;
        DisplayName = Type == CardElementType.HStack ? "Horizontal Stack" : "Vertical Stack";
        CanHaveChildren = true;
        IsSystemElement = false;
    }

    partial void OnOrientationChanged(StackOrientation value)
    {
        Type = value == StackOrientation.Horizontal ? CardElementType.HStack : CardElementType.VStack;
    }
}

public partial class LabelElementModel : CardElementModel
{
    [ObservableProperty]
    public partial string Text { get; set; } = "{ModName}";

    [ObservableProperty]
    public partial string FontFamily { get; set; } = "Segoe UI";

    [ObservableProperty]
    public partial double FontSize { get; set; } = 14.0;

    [ObservableProperty]
    public partial string TextColorHex { get; set; } = "#FFFFFF";

    [ObservableProperty]
    public partial bool IsBold { get; set; }

    [ObservableProperty]
    public partial bool IsItalic { get; set; }

    [ObservableProperty]
    public partial bool EnableCharacterEllipsis { get; set; } = true;

    public LabelElementModel()
    {
        Type = CardElementType.Label;
        DisplayName = "Text Label";
        CanHaveChildren = false;
        IsSystemElement = false;
    }
}

public partial class SystemElementModel : CardElementModel
{
    public SystemElementModel(CardElementType systemType, string defaultName)
    {
        Type = systemType;
        DisplayName = defaultName;
        IsSystemElement = true;
        CanHaveChildren = systemType == CardElementType.Root;
    }
}

public partial class RootElementModel : CardElementModel
{
    [ObservableProperty]
    public partial double CardWidth { get; set; } = 220;

    [ObservableProperty]
    public partial double CardHeight { get; set; } = 320;

    [ObservableProperty]
    public partial double CornerRadius { get; set; } = 8;

    [ObservableProperty]
    public partial double BorderThickness { get; set; } = 1;

    [ObservableProperty]
    public partial string BorderBrushHex { get; set; } = "#1AFFFFFF";

    [ObservableProperty]
    public partial bool ShadowEnabled { get; set; } = true;

    [ObservableProperty]
    public partial string ShadowTranslation { get; set; } = "0,0,16";

    public RootElementModel()
    {
        Type = CardElementType.Root;
        DisplayName = "Card (Root)";
        IsSystemElement = true;
        CanHaveChildren = true;
    }
}

#endregion