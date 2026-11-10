using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using WinRT.Interop;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Views.Controls.ModBrowsing;
using WinUIModToggler.UI.Views.Pages.Main.CardStyleVisualEditor;
using WinUIModToggler.ViewModels.CardStyleEditor;
using WinUIModToggler.ViewModels.CardStyleEditor.Pages;
using WinUIModToggler.ViewModels.Mods;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Views.Pages.Main;

public sealed partial class EnabledPage : Page
{
    public CardStyleEditorViewModel ViewModel { get; }

    public EnabledPage()
    {
        ViewModel = App.Services.GetRequiredService<CardStyleEditorViewModel>();
        this.InitializeComponent();

        ViewModel.StyleChanged += OnStyleChanged;
        Loaded += EnabledPage_Loaded;
        Unloaded += EnabledPage_Unloaded;
    }

    private CardElementDefinition? _currentEditingElement;

    private void EnabledPage_Loaded(object sender, RoutedEventArgs e)
    {
        RecreatePreviewCard();

        if (ViewModel.RootNodes.Count > 0)
        {
            var rootItem = ViewModel.RootNodes[0];
            ElementTreeView.SelectedItem = rootItem;

            if (PropertyFrame.Content is null)
            {
                NavigateToPropertiesPage(rootItem.Model);
            }

            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (ViewModel.RootNodes.Count > 0)
                {
                    ElementTreeView.SelectedItem = ViewModel.RootNodes[0];
                }
            });
        }
    }

    private void EnabledPage_Unloaded(object sender, RoutedEventArgs e)
    {
        // Keep subscription active while page is cached
    }

    private void OnStyleChanged()
    {
        RecreatePreviewCard();
    }

    private ModCardViewModel? _previewViewModel;

    private void RecreatePreviewCard()
    {
        var card = new ModCard2
        {
            IsPreviewMode = true
        };
        var runtime = App.Services.GetService<AppRuntimeContext>();
        _previewViewModel ??= ModCardViewModel.CreatePreviewSample(ViewModel.CurrentStyle, runtime);
        _previewViewModel.CardStyle2 = ViewModel.CurrentStyle;
        if (PreviewContextComboBox != null)
        {
            _previewViewModel.IsInBrowsePage = PreviewContextComboBox.SelectedIndex == 1;
        }
        card.DataContext = _previewViewModel;
        card.ApplyStyle(ViewModel.CurrentStyle);
        PreviewCardHost.Content = card;
    }

    private void PreviewContextComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_previewViewModel is null) return;
        _previewViewModel.IsInBrowsePage = PreviewContextComboBox.SelectedIndex == 1;
    }

    // ==========================================
    // 🗂️ LEFT SIDEBAR TABS (LAYERS vs ASSETS)
    // ==========================================
    private void LeftSidebarSelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (LayersPane is null || AssetsPane is null)
            return;

        bool isLayers = ReferenceEquals(sender.SelectedItem, LayersTabItem);
        LayersPane.Visibility = isLayers ? Visibility.Visible : Visibility.Collapsed;
        AssetsPane.Visibility = isLayers ? Visibility.Collapsed : Visibility.Visible;
    }

    // ==========================================
    // 🌳 TREE SELECTION & NAVIGATION
    // ==========================================
    private void ElementTreeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
    {
        object? itemToSelect = args.AddedItems.Count > 0 ? args.AddedItems[0] : sender.SelectedItem;
        if (TryExtractTreeItem(itemToSelect, out var selectedTreeItem))
        {
            NavigateToPropertiesPage(selectedTreeItem.Model);
        }
    }

    private void ElementTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (TryExtractTreeItem(args.InvokedItem, out var selectedTreeItem))
        {
            if (!ReferenceEquals(sender.SelectedItem, selectedTreeItem))
            {
                sender.SelectedItem = selectedTreeItem;
            }
            NavigateToPropertiesPage(selectedTreeItem.Model);
        }
    }

    private static bool TryExtractTreeItem(object? item, out CardLayerTreeItemViewModel treeItemVm)
    {
        switch (item)
        {
            case CardLayerTreeItemViewModel vm:
                treeItemVm = vm;
                return true;
            case TreeViewNode { Content: CardLayerTreeItemViewModel nodeVm }:
                treeItemVm = nodeVm;
                return true;
            case FrameworkElement { DataContext: CardLayerTreeItemViewModel contextVm }:
                treeItemVm = contextVm;
                return true;
            default:
                treeItemVm = null!;
                return false;
        }
    }

    private void NavigateToPropertiesPage(CardElementDefinition element, bool force = false)
    {
        if (element is null)
            return;

        if (!force && ReferenceEquals(_currentEditingElement, element))
            return;

        _currentEditingElement = element;

        Type pageType = element.ElementType switch
        {
            CardElementType.Root => typeof(RootPropertiesPage),
            CardElementType.HStack or CardElementType.VStack or CardElementType.Frame => typeof(StackPropertiesPage),
            CardElementType.Label => typeof(LabelPropertiesPage),
            CardElementType.Image => typeof(ImagePropertiesPage),
            CardElementType.Icon => typeof(IconPropertiesPage),
            CardElementType.FlipView or CardElementType.PrevButton or CardElementType.NextButton or CardElementType.ActiveBorder => typeof(SystemPropertiesPage),
            _ => typeof(DefaultPropertiesPage)
        };

        var navArgs = new CardElementPropertiesNavigationArgs
        {
            Element = element,
            Style = ViewModel.CurrentStyle,
            OnElementChanged = ViewModel.NotifyElementModified
        };

        PropertyFrame.Navigate(pageType, navArgs);
    }

    // ==========================================
    // 🔒 DRAG & DROP PROTECTION & SYNC
    // ==========================================
    private void ElementTreeView_DragItemsStarting(TreeView sender, TreeViewDragItemsStartingEventArgs args)
    {
        // Prevent dragging the Root element itself
        foreach (var item in args.Items)
        {
            if (TryExtractTreeItem(item, out var vm) && vm.IsRoot)
            {
                args.Cancel = true;
                return;
            }
        }
    }

    private void ElementTreeView_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
    {
        ViewModel.EnforceAndSyncTreeHierarchy();
    }

    // ==========================================
    // 👁️ VISIBILITY TOGGLE
    // ==========================================
    private void ToggleVisibilityButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CardLayerTreeItemViewModel itemVm })
        {
            itemVm.ToggleVisibility();
        }
    }

    // ==========================================
    // 🖱️ RIGHT-CLICK CONTEXT MENU ON TREE ITEMS
    // ==========================================
    private void TreeViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || !TryExtractTreeItem(fe, out var targetItem))
            return;

        e.Handled = true;
        ElementTreeView.SelectedItem = targetItem;
        NavigateToPropertiesPage(targetItem.Model);

        var menu = BuildTreeItemContextMenu(targetItem);
        if (menu.Items.Count == 0)
            return;

        CursorFix.SetEnabled(menu, true);
        menu.ShowAt(fe, e.GetPosition(fe));
    }

    private MenuFlyout BuildTreeItemContextMenu(CardLayerTreeItemViewModel targetItem)
    {
        var menu = new MenuFlyout();

        if (targetItem.Model.CanHaveChildren)
        {
            var addSubMenu = new MenuFlyoutSubItem
            {
                Text = "Add Element",
                Icon = new FontIcon { Glyph = "\uE710" }
            };

            var addHStack = new MenuFlyoutItem
            {
                Text = "Horizontal Stack (HStack)",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.HStack)
            };
            addHStack.Click += (_, _) =>
            {
                var added = ViewModel.AddChildElement(targetItem, CardElementType.HStack);
                ElementTreeView.SelectedItem = added;
                NavigateToPropertiesPage(added.Model);
            };

            var addVStack = new MenuFlyoutItem
            {
                Text = "Vertical Stack (VStack)",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.VStack)
            };
            addVStack.Click += (_, _) =>
            {
                var added = ViewModel.AddChildElement(targetItem, CardElementType.VStack);
                ElementTreeView.SelectedItem = added;
                NavigateToPropertiesPage(added.Model);
            };

            var addLabel = new MenuFlyoutItem
            {
                Text = "Text Label",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.Label)
            };
            addLabel.Click += (_, _) =>
            {
                var added = ViewModel.AddChildElement(targetItem, CardElementType.Label);
                ElementTreeView.SelectedItem = added;
                NavigateToPropertiesPage(added.Model);
            };

            var addImage = new MenuFlyoutItem
            {
                Text = "Image",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.Image)
            };
            addImage.Click += (_, _) =>
            {
                var added = ViewModel.AddChildElement(targetItem, CardElementType.Image);
                ElementTreeView.SelectedItem = added;
                NavigateToPropertiesPage(added.Model);
            };

            var addFrame = new MenuFlyoutItem
            {
                Text = "Frame",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.Frame)
            };
            addFrame.Click += (_, _) =>
            {
                var added = ViewModel.AddChildElement(targetItem, CardElementType.Frame);
                ElementTreeView.SelectedItem = added;
                NavigateToPropertiesPage(added.Model);
            };

            addSubMenu.Items.Add(addHStack);
            addSubMenu.Items.Add(addVStack);
            addSubMenu.Items.Add(addFrame);
            addSubMenu.Items.Add(addLabel);
            addSubMenu.Items.Add(addImage);

            menu.Items.Add(addSubMenu);
        }

        if (!targetItem.IsRoot && !targetItem.Model.IsSystemElement)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            var wrapSubMenu = new MenuFlyoutSubItem
            {
                Text = "Wrap in",
                Icon = new FontIcon { Glyph = "\uE71D" }
            };

            var wrapHStack = new MenuFlyoutItem
            {
                Text = "Horizontal Stack (HStack)",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.HStack)
            };
            wrapHStack.Click += (_, _) =>
            {
                var wrapped = ViewModel.WrapElementInStack(targetItem, CardStackOrientation.Horizontal);
                if (wrapped != null)
                {
                    ElementTreeView.SelectedItem = wrapped;
                    NavigateToPropertiesPage(wrapped.Model);
                }
            };

            var wrapVStack = new MenuFlyoutItem
            {
                Text = "Vertical Stack (VStack)",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.VStack)
            };
            wrapVStack.Click += (_, _) =>
            {
                var wrapped = ViewModel.WrapElementInStack(targetItem, CardStackOrientation.Vertical);
                if (wrapped != null)
                {
                    ElementTreeView.SelectedItem = wrapped;
                    NavigateToPropertiesPage(wrapped.Model);
                }
            };

            var wrapFrame = new MenuFlyoutItem
            {
                Text = "Frame",
                Icon = CardLayerTreeItemViewModel.CreateIconElement(CardElementType.Frame)
            };
            wrapFrame.Click += (_, _) =>
            {
                var wrapped = ViewModel.WrapElementInStack(targetItem, CardStackOrientation.Frame);
                if (wrapped != null)
                {
                    ElementTreeView.SelectedItem = wrapped;
                    NavigateToPropertiesPage(wrapped.Model);
                }
            };

            wrapSubMenu.Items.Add(wrapHStack);
            wrapSubMenu.Items.Add(wrapVStack);
            wrapSubMenu.Items.Add(wrapFrame);
            menu.Items.Add(wrapSubMenu);

            menu.Items.Add(new MenuFlyoutSeparator());

            var duplicateItem = new MenuFlyoutItem
            {
                Text = "Duplicate",
                Icon = new FontIcon { Glyph = "\uE8C8" }
            };
            duplicateItem.Click += (_, _) =>
            {
                var duplicated = ViewModel.DuplicateElement(targetItem);
                if (duplicated != null)
                {
                    ElementTreeView.SelectedItem = duplicated;
                    NavigateToPropertiesPage(duplicated.Model);
                }
            };

            var deleteItem = new MenuFlyoutItem
            {
                Text = "Delete",
                Icon = new FontIcon { Glyph = "\uE74D" }
            };
            deleteItem.Click += (_, _) =>
            {
                ViewModel.DeleteElement(targetItem);
                _currentEditingElement = null;
                if (ViewModel.RootNodes.Count > 0)
                {
                    ElementTreeView.SelectedItem = ViewModel.RootNodes[0];
                    NavigateToPropertiesPage(ViewModel.RootNodes[0].Model, force: true);
                }
            };

            menu.Items.Add(duplicateItem);
            menu.Items.Add(deleteItem);
        }

        return menu;
    }

    // ==========================================
    // 💾 SAVE & ASSET ACTIONS
    // ==========================================
    private async void SaveStyleButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ViewModel.SaveStyle();

            if (SaveStyleButton.Content is StackPanel sp && sp.Children.Count >= 2)
            {
                if (sp.Children[0] is FontIcon icon && sp.Children[1] is TextBlock textBlock)
                {
                    icon.Glyph = "\uE73E"; // Checkmark
                    textBlock.Text = "Saved!";
                    await System.Threading.Tasks.Task.Delay(1500);
                    icon.Glyph = "\uE74E"; // Disk
                    textBlock.Text = "Save Style";
                }
            }
        }
        catch (Exception ex)
        {
            var dialog = new ContentDialog
            {
                Title = "Error Saving Style",
                Content = ex.Message,
                CloseButtonText = "OK",
                XamlRoot = XamlRoot
            };
            await dialog.ShowAsync();
        }
    }

    private async void ImportAssetButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.List,
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".ttf");
        picker.FileTypeFilter.Add(".otf");
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".svg");

        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            ViewModel.ImportAsset(file.Path);
        }
    }

    private void DeleteAssetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CardAssetItemViewModel assetVm })
        {
            assetVm.DeleteAsset();
        }
    }
}

public sealed partial class DefaultPropertiesPage : Page { }
