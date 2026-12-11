using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor;

public sealed partial class CardLayerTreeItemViewModel : ObservableObject
{
    private readonly Action _onChanged;

    public CardElementDefinition Model { get; }
    public CardLayerTreeItemViewModel? Parent { get; set; }

    public bool IsRoot => Model.ElementType == CardElementType.Root;
    public bool IsPinned => Model.ElementType is CardElementType.ActiveBorder
        or CardElementType.PrevButton or CardElementType.NextButton;
    public Visibility VisibilityButtonVisibility => IsRoot ? Visibility.Collapsed : Visibility.Visible;

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string IconGlyph { get; set; } = "\uE713";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IconGeometry))]
    public partial string IconPathData { get; set; } = string.Empty;

    public Geometry IconGeometry => (Geometry)XamlBindingHelper.ConvertValue(
        typeof(Geometry),
        string.IsNullOrWhiteSpace(IconPathData) ? ResolveIconPathData(Model.ElementType) : IconPathData);

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibilityIconGlyph))]
    [NotifyPropertyChangedFor(nameof(RowOpacity))]
    public partial bool IsVisible { get; set; } = true;

    public string VisibilityIconGlyph => IsVisible ? "\uE7B3" : "\uED1A";
    public double RowOpacity => IsVisible ? 1.0 : 0.45;

    public ObservableCollection<CardLayerTreeItemViewModel> Children { get; } = [];

    public CardLayerTreeItemViewModel(
        CardElementDefinition model,
        Action onChanged,
        CardLayerTreeItemViewModel? parent = null,
        bool defaultExpanded = true)
    {
        Model = model;
        Parent = parent;
        _onChanged = onChanged;
        DisplayName = model.DisplayName;
        IconGlyph = ResolveIconGlyph(model.ElementType);
        IconPathData = ResolveIconPathData(model.ElementType);
        IsVisible = model.IsVisible;
        IsExpanded = defaultExpanded;

        foreach (var child in model.Children)
        {
            Children.Add(new CardLayerTreeItemViewModel(child, onChanged, this, defaultExpanded));
        }
    }

    public void ToggleVisibility()
    {
        if (IsRoot)
            return;

        IsVisible = !IsVisible;
        Model.IsVisible = IsVisible;
        _onChanged();
    }

    public void RefreshMetadataFromModel()
    {
        DisplayName = Model.DisplayName;
        IconGlyph = ResolveIconGlyph(Model.ElementType);
        IconPathData = ResolveIconPathData(Model.ElementType);
        IsVisible = Model.IsVisible;
    }

    public static PathIcon CreateIconElement(CardElementType type) => new()
    {
        Width = 16,
        Height = 16,
        Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), ResolveIconPathData(type))
    };

    public static string ResolveIconPathData(CardElementType type) => type switch
    {
        // Portrait Mod Card with bottom info overlay bar
        CardElementType.Root =>
            "F0 M 4.5,1 H 11.5 A 2,2 0 0 1 13.5,3 V 13 A 2,2 0 0 1 11.5,15 H 4.5 A 2,2 0 0 1 2.5,13 V 3 A 2,2 0 0 1 4.5,1 Z " +
            "M 4.6,2.3 H 11.4 A 0.8,0.8 0 0 1 12.2,3.1 V 9.8 H 3.8 V 3.1 A 0.8,0.8 0 0 1 4.6,2.3 Z " +
            "M 3.8,11 H 12.2 V 12.9 A 0.8,0.8 0 0 1 11.4,13.7 H 4.6 A 0.8,0.8 0 0 1 3.8,12.9 Z",

        // Multi-slide image carousel
        CardElementType.FlipView =>
            "F0 M 3,2.5 H 10 A 1.5,1.5 0 0 1 11.5,4 V 12 A 1.5,1.5 0 0 1 10,13.5 H 3 A 1.5,1.5 0 0 1 1.5,12 V 4 A 1.5,1.5 0 0 1 3,2.5 Z " +
            "M 2.8,3.8 H 10.2 V 9.8 L 8.0,7.6 L 5.2,10.4 L 3.8,9.0 L 2.8,10.0 Z " +
            "M 4.8,4.6 A 1.0,1.0 0 1 1 4.8,6.6 A 1.0,1.0 0 1 1 4.8,4.6 Z " +
            "M 12.8,4.0 H 13.5 A 0.8,0.8 0 0 1 14.3,4.8 V 11.2 A 0.8,0.8 0 0 1 13.5,12.0 H 12.8 Z",

        // Circular button with left chevron
        CardElementType.PrevButton =>
            "F0 M 8,1.5 A 6.5,6.5 0 1 1 8,14.5 A 6.5,6.5 0 1 1 8,1.5 Z " +
            "M 8,2.8 A 5.2,5.2 0 1 1 8,13.2 A 5.2,5.2 0 1 1 8,2.8 Z " +
            "M 9.2,5.0 L 10.1,5.9 L 7.5,8.0 L 10.1,10.1 L 9.2,11.0 L 5.7,8.0 Z",

        // Circular button with right chevron
        CardElementType.NextButton =>
            "F0 M 8,1.5 A 6.5,6.5 0 1 1 8,14.5 A 6.5,6.5 0 1 1 8,1.5 Z " +
            "M 8,2.8 A 5.2,5.2 0 1 1 8,13.2 A 5.2,5.2 0 1 1 8,2.8 Z " +
            "M 6.8,5.0 L 10.3,8.0 L 6.8,11.0 L 5.9,10.1 L 8.5,8.0 L 5.9,5.9 Z",

        // Corner selection brackets with center diamond accent
        CardElementType.ActiveBorder =>
            "F0 M 4,1.5 H 6.5 V 2.8 H 4 A 1.2,1.2 0 0 0 2.8,4 V 6.5 H 1.5 V 4 A 2.5,2.5 0 0 1 4,1.5 Z " +
            "M 9.5,1.5 H 12 A 2.5,2.5 0 0 1 14.5,4 V 6.5 H 13.2 V 4 A 1.2,1.2 0 0 0 12,2.8 H 9.5 Z " +
            "M 13.2,9.5 H 14.5 V 12 A 2.5,2.5 0 0 1 12,14.5 H 9.5 V 13.2 H 12 A 1.2,1.2 0 0 0 13.2,12 Z " +
            "M 1.5,9.5 H 2.8 V 12 A 1.2,1.2 0 0 0 4,13.2 H 6.5 V 14.5 H 4 A 2.5,2.5 0 0 1 1.5,12 Z " +
            "M 8,5.5 L 10.5,8 L 8,10.5 L 5.5,8 Z",

        // Two vertical columns side-by-side (Horizontal Stack)
        CardElementType.HStack =>
            "F0 M 3,2 H 5.7 A 1.5,1.5 0 0 1 7.2,3.5 V 12.5 A 1.5,1.5 0 0 1 5.7,14 H 3 A 1.5,1.5 0 0 1 1.5,12.5 V 3.5 A 1.5,1.5 0 0 1 3,2 Z " +
            "M 3.3,3.3 H 5.4 A 0.5,0.5 0 0 1 5.9,3.8 V 12.2 A 0.5,0.5 0 0 1 5.4,12.7 H 3.3 A 0.5,0.5 0 0 1 2.8,12.2 V 3.8 A 0.5,0.5 0 0 1 3.3,3.3 Z " +
            "M 10.3,2 H 13 A 1.5,1.5 0 0 1 14.5,3.5 V 12.5 A 1.5,1.5 0 0 1 13,14 H 10.3 A 1.5,1.5 0 0 1 8.8,12.5 V 3.5 A 1.5,1.5 0 0 1 10.3,2 Z " +
            "M 10.6,3.3 H 12.7 A 0.5,0.5 0 0 1 13.2,3.8 V 12.2 A 0.5,0.5 0 0 1 12.7,12.7 H 10.6 A 0.5,0.5 0 0 1 10.1,12.2 V 3.8 A 0.5,0.5 0 0 1 10.6,3.3 Z",

        // Two horizontal rows stacked vertically (Vertical Stack)
        CardElementType.VStack =>
            "F0 M 3.5,1.5 H 12.5 A 1.5,1.5 0 0 1 14,3 V 5.7 A 1.5,1.5 0 0 1 12.5,7.2 H 3.5 A 1.5,1.5 0 0 1 2,5.7 V 3 A 1.5,1.5 0 0 1 3.5,1.5 Z " +
            "M 3.8,2.8 H 12.2 A 0.5,0.5 0 0 1 12.7,3.3 V 5.4 A 0.5,0.5 0 0 1 12.2,5.9 H 3.8 A 0.5,0.5 0 0 1 3.3,5.4 V 3.3 A 0.5,0.5 0 0 1 3.8,2.8 Z " +
            "M 3.5,8.8 H 12.5 A 1.5,1.5 0 0 1 14,10.3 V 13 A 1.5,1.5 0 0 1 12.5,14.5 H 3.5 A 1.5,1.5 0 0 1 2,13 V 10.3 A 1.5,1.5 0 0 1 3.5,8.8 Z " +
            "M 3.8,10.1 H 12.2 A 0.5,0.5 0 0 1 12.7,10.6 V 12.7 A 0.5,0.5 0 0 1 12.2,13.2 H 3.8 A 0.5,0.5 0 0 1 3.3,12.7 V 10.6 A 0.5,0.5 0 0 1 3.8,10.1 Z",

        // Figma-style '#' Frame bounding grid with corner extensions
        CardElementType.Frame =>
            "F0 M 4.0,1.5 H 5.3 V 4.0 H 10.7 V 1.5 H 12.0 V 4.0 H 14.5 V 5.3 H 12.0 V 10.7 H 14.5 V 12.0 H 12.0 V 14.5 H 10.7 V 12.0 H 5.3 V 14.5 H 4.0 V 12.0 H 1.5 V 10.7 H 4.0 V 5.3 H 1.5 V 4.0 H 4.0 Z " +
            "M 5.3,5.3 H 10.7 V 10.7 H 5.3 Z",

        // Typography serif 'T'
        CardElementType.Label =>
            "F0 M 2.5,2.0 H 13.5 V 4.8 H 12.2 V 3.3 H 8.7 V 12.7 H 10.5 V 14.0 H 5.5 V 12.7 H 7.3 V 3.3 H 3.8 V 4.8 H 2.5 Z",

        // Picture frame with sun and mountain peaks
        CardElementType.Image =>
            "F0 M 3.5,2 H 12.5 A 2,2 0 0 1 14.5,4 V 12 A 2,2 0 0 1 12.5,14 H 3.5 A 2,2 0 0 1 1.5,12 V 4 A 2,2 0 0 1 3.5,2 Z " +
            "M 3.5,3.3 H 12.5 A 0.7,0.7 0 0 1 13.2,4 V 10.2 L 10.2,7.2 L 6.8,10.6 L 5.0,8.8 L 2.8,11.0 V 4 A 0.7,0.7 0 0 1 3.5,3.3 Z " +
            "M 5.5,4.6 A 1.2,1.2 0 1 1 5.5,7.0 A 1.2,1.2 0 1 1 5.5,4.6 Z",

        // Hollow 5-point star symbol
        CardElementType.Icon =>
            "F0 M 8.0,1.2 L 9.9,5.3 L 14.4,5.9 L 11.1,9.0 L 11.9,13.5 L 8.0,11.3 L 4.1,13.5 L 4.9,9.0 L 1.6,5.9 L 6.1,5.3 Z " +
            "M 8.0,4.1 L 6.9,6.5 L 4.3,6.8 L 6.2,8.6 L 5.7,11.2 L 8.0,9.9 L 10.3,11.2 L 9.8,8.6 L 11.7,6.8 L 9.1,6.5 Z",

        // Empty state box with X cross
        _ =>
            "F0 M 4,2 H 12 A 2,2 0 0 1 14,4 V 12 A 2,2 0 0 1 12,14 H 4 A 2,2 0 0 1 2,12 V 4 A 2,2 0 0 1 4,2 Z " +
            "M 4,3.3 H 12 A 0.7,0.7 0 0 1 12.7,4 V 12 A 0.7,0.7 0 0 1 12,12.7 H 4 A 0.7,0.7 0 0 1 3.3,12 V 4 A 0.7,0.7 0 0 1 4,3.3 Z " +
            "M 5.8,4.9 L 8.0,7.1 L 10.2,4.9 L 11.1,5.8 L 8.9,8.0 L 11.1,10.2 L 10.2,11.1 L 8.0,8.9 L 5.8,11.1 L 4.9,10.2 L 7.1,8.0 L 4.9,5.8 Z"
    };

    public static string ResolveIconGlyph(CardElementType type) => type switch
    {
        CardElementType.Root => "\uE8FF",
        CardElementType.FlipView => "\uEB9F",
        CardElementType.PrevButton => "\uE76B",
        CardElementType.NextButton => "\uE76C",
        CardElementType.ActiveBorder => "\uE91B",
        CardElementType.HStack => "\uE8B7",
        CardElementType.VStack => "\uE8FD",
        CardElementType.Frame => "\uE74C",
        CardElementType.Label => "\uE8C9",
        CardElementType.Image => "\uEB9F",
        CardElementType.Icon => "\uE734",
        _ => "\uE713"
    };
}
