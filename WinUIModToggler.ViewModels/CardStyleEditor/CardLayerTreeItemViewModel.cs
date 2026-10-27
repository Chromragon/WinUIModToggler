using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor;

public sealed partial class CardLayerTreeItemViewModel : ObservableObject
{
    private readonly Action _onChanged;

    public CardElementDefinition Model { get; }
    public CardLayerTreeItemViewModel? Parent { get; set; }

    public bool IsRoot => Model.ElementType == CardElementType.Root;
    public Visibility VisibilityButtonVisibility => IsRoot ? Visibility.Collapsed : Visibility.Visible;

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string IconGlyph { get; set; } = "\uE713";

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
        IsVisible = Model.IsVisible;
    }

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
