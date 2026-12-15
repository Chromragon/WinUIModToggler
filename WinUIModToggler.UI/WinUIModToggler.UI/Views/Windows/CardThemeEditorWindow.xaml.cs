using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using VirtualKey = Windows.System.VirtualKey;
using Windows.UI.Core;
using WinRT.Interop;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.UI.Views.Controls.CardThemeEditor;
using WinUIModToggler.UI.Views.Controls.ModBrowsing;
using WinUIModToggler.UI.Views.Pages.Main.CardThemeVisualEditor;
using WinUIModToggler.ViewModels.CardThemeEditor;
using WinUIModToggler.ViewModels.CardThemeEditor.Pages;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Windows;

public sealed partial class CardThemeEditorWindow : Window
{
    public string ThemeId { get; }
    public CardThemeEditorViewModel ViewModel { get; }

    private readonly ModalService _modalService = new();
    private readonly AppRuntimeContext _runtime;
    private readonly DispatcherQueueTimer _previewRefreshTimer;
    private readonly WindowMaterialBackdrop _previewBackdrop = new();
    private readonly List<string> _recentPreviewTints = [];
    private AppBackdrop? _previewBackdropOverride;
    private string? _previewTintOverride;
    private bool _isTintPickerOpen;
    private ElementTheme _appTheme;
    private ElementTheme _editorMode;
    private string? _previewImagePath;
    private CardElementDefinition? _currentEditingElement;
    private ModCardViewModel? _previewViewModel;
    private bool _allowClose;
    private bool _isClosePromptOpen;

    public CardThemeEditorWindow(string themeId)
    {
        _runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        ViewModel = new CardThemeEditorViewModel(_runtime, themeId);
        ThemeId = ViewModel.CurrentStyle.Id;

        InitializeComponent();
        _previewRefreshTimer = DispatcherQueue.CreateTimer();
        _previewRefreshTimer.Interval = TimeSpan.FromMilliseconds(50);
        _previewRefreshTimer.IsRepeating = false;
        _previewRefreshTimer.Tick += OnPreviewRefreshTick;
        _modalService.AttachHost(EditorModalHost, EditorSurface);
        BuildPreviewTintMenu();
        RefreshInheritedPreviewAppearance();
        SystemBackdrop = _previewBackdrop;

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(EditorTitleBar);
        AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        WindowCaptionAppearance.Attach(this, RootGrid);
        WindowPlacementHelper.Center(window: AppWindow, width: 1280, height: 840);
        Title = ViewModel.WindowTitle;

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.StyleChanged += OnStyleChanged;
        RootGrid.Loaded += RootGrid_Loaded;
        AppWindow.Closing += OnAppWindowClosing;
        Activated += OnEditorActivationChanged;
        Closed += OnWindowClosed;
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CardThemeEditorViewModel.WindowTitle))
        {
            Title = ViewModel.WindowTitle;
        }
    }

    private void OnEditorActivationChanged(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs e)
    {
        double opacity = e.WindowActivationState == Microsoft.UI.Xaml.WindowActivationState.Deactivated
            ? WindowCaptionAppearance.InactiveContentOpacity
            : 1;
        EditorTitleText.Opacity = opacity;
        EditorSubtitleText.Opacity = opacity;
    }

    private void EditorTitleBar_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateTitleBarInsets();

    private void UpdateTitleBarInsets()
    {
        if (EditorTitleBar.XamlRoot is not { } root)
            return;

        var titleBar = AppWindow.TitleBar;
        TitleBarLeftInset.Width = new GridLength(titleBar.LeftInset / root.RasterizationScale);
        TitleBarRightInset.Width = new GridLength(titleBar.RightInset / root.RasterizationScale);
    }

    private void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateTitleBarInsets();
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

    private void OnWindowClosed(object sender, WindowEventArgs e)
    {
        _previewRefreshTimer.Stop();
        _previewRefreshTimer.Tick -= OnPreviewRefreshTick;
        _modalService.DetachHost();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.StyleChanged -= OnStyleChanged;
        RootGrid.Loaded -= RootGrid_Loaded;
        Activated -= OnEditorActivationChanged;
        AppWindow.Closing -= OnAppWindowClosing;
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!CanCloseEditor())
            args.Cancel = true;
    }

    private bool CanCloseEditor()
    {
        if (_allowClose)
            return true;

        if (_isClosePromptOpen || _modalService.IsOpen)
            return false;

        if (!ViewModel.HasUnsavedChanges)
            return true;

        _ = PromptSaveBeforeCloseAsync();
        return false;
    }

    private async Task PromptSaveBeforeCloseAsync()
    {
        if (RootGrid.XamlRoot is null)
            return;

        _isClosePromptOpen = true;
        try
        {
            var prompt = new UnsavedThemeChangesModalContent(ViewModel.StyleDisplayName, _modalService.Close);
            await _modalService.ShowAsync(prompt, closeOnBackdropClick: false, closeOnEscape: false);

            switch (prompt.Choice)
            {
                case UnsavedThemeChangesChoice.Save:
                    ViewModel.SaveStyle();
                    ForceClose();
                    break;
                case UnsavedThemeChangesChoice.Discard:
                    ForceClose();
                    break;
            }
        }
        catch (Exception ex)
        {
            await ShowEditorErrorAsync(ex, "Error Saving Theme");
        }
        finally
        {
            _isClosePromptOpen = false;
        }
    }

    private void OnStyleChanged()
    {
        // Keep property edits live while coalescing the more expensive preview rebuilds.
        if (!_previewRefreshTimer.IsRunning)
            _previewRefreshTimer.Start();
    }

    private void OnPreviewRefreshTick(DispatcherQueueTimer sender, object args) => RecreatePreviewCard();

    internal void ApplyAppMode(ElementTheme theme)
    {
        _appTheme = theme;
        if (_editorMode == ElementTheme.Default)
            RootGrid.RequestedTheme = theme;
    }

    internal void RefreshInheritedPreviewAppearance()
    {
        if (_previewBackdropOverride is null)
            ApplyPreviewBackdrop(_runtime.AppBackdrop);
        if (_previewTintOverride is null && !_isTintPickerOpen)
            ApplyPreviewTint();
    }

    private void BuildPreviewTintMenu()
    {
        PreviewBackgroundMenu.Items.Clear();
        AddPreviewTintOption("Use app setting", null);
        AddPreviewTintOption("No tint", BackgroundColorPresets.DefaultName);
        PreviewBackgroundMenu.Items.Add(new MenuFlyoutSeparator());

        var names = _recentPreviewTints.Concat(BackgroundColorPresets.Names
                .Where(name => name != BackgroundColorPresets.DefaultName)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Take(10);
        foreach (string name in names)
            AddPreviewTintOption(name, name, includeSwatch: true);

        PreviewBackgroundMenu.Items.Add(new MenuFlyoutSeparator());
        var allPresets = new MenuFlyoutItem { Text = "All tint presets…" };
        allPresets.Click += ShowTintPalette_Click;
        PreviewBackgroundMenu.Items.Add(allPresets);
    }

    private void AddPreviewTintOption(string label, string? preset, bool includeSwatch = false)
    {
        var item = new RadioMenuFlyoutItem
        {
            Text = label,
            GroupName = "PreviewBackgroundTint",
            IsChecked = preset == _previewTintOverride
        };
        if (includeSwatch)
        {
            item.Icon = new PathIcon
            {
                Width = 12,
                Height = 12,
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), "M 0,0 H 12 V 12 H 0 Z"),
                Foreground = BackgroundColorPresets.CreateBrush(preset, alpha: 255)
            };
        }
        item.Click += (_, _) => SelectPreviewTint(preset);
        PreviewBackgroundMenu.Items.Add(item);
    }

    private void SelectPreviewTint(string? preset)
    {
        _previewTintOverride = preset;
        if (preset is not null && preset != BackgroundColorPresets.DefaultName)
        {
            _recentPreviewTints.Remove(preset);
            _recentPreviewTints.Insert(0, preset);
            if (_recentPreviewTints.Count > 10)
                _recentPreviewTints.RemoveAt(10);
        }

        ApplyPreviewTint();
        DispatcherQueue.TryEnqueue(BuildPreviewTintMenu);
    }

    private void ApplyPreviewTint() =>
        PreviewBackgroundTint.Background = _previewTintOverride is { } preset
            ? BackgroundColorPresets.CreateBrush(preset)
            : AppColorPalette.CreateTint(_runtime.GetEffectiveColorPreset(RootGrid.ActualTheme == ElementTheme.Light));

    private async void ShowTintPalette_Click(object sender, RoutedEventArgs e)
    {
        if (_modalService.IsOpen)
            return;

        var palette = new PreviewTintPalette(
            _previewTintOverride,
            preset => PreviewBackgroundTint.Background = BackgroundColorPresets.CreateBrush(preset),
            _modalService.Close);
        _isTintPickerOpen = true;
        try
        {
            await _modalService.ShowAsync(palette);
            if (palette.AppliedPreset is { } preset)
                SelectPreviewTint(preset);
        }
        finally
        {
            _isTintPickerOpen = false;
            ApplyPreviewTint();
        }
    }

    private void EditorMode_Click(object sender, RoutedEventArgs e)
    {
        _editorMode = Enum.Parse<ElementTheme>((string)((MenuFlyoutItem)sender).Tag);
        RootGrid.RequestedTheme = _editorMode == ElementTheme.Default ? _appTheme : _editorMode;
    }

    private void PreviewBackdrop_Click(object sender, RoutedEventArgs e)
    {
        _previewBackdropOverride = sender is MenuFlyoutItem { Tag: string tag }
            ? Enum.Parse<AppBackdrop>(tag)
            : null;
        ApplyPreviewBackdrop(_previewBackdropOverride ?? _runtime.AppBackdrop);
    }

    private void ApplyPreviewBackdrop(AppBackdrop backdrop) =>
        SolidBackdrop.Visibility = _previewBackdrop.SetMaterial(backdrop)
            ? Visibility.Collapsed
            : Visibility.Visible;

    private void RecreatePreviewCard()
    {
        _previewViewModel ??= ModCardViewModel.CreatePreviewSample(
            ViewModel.CurrentStyle,
            _runtime,
            usePrimaryNamespace: PrimaryNamespaceItem.IsChecked,
            isEnabled: EnabledPreviewItem.IsChecked,
            showTarget: ShowTargetItem.IsChecked,
            showAuthor: ShowAuthorItem.IsChecked,
            showVersion: ShowVersionItem.IsChecked);
        _previewViewModel.CardTheme = ViewModel.CurrentStyle;
        _previewViewModel.CardPage = BrowsePreviewItem.IsChecked ? ModCardPage.Browse
            : PresetsPreviewItem.IsChecked ? ModCardPage.Presets : ModCardPage.Selection;
        UpdatePreviewImage();

        var card = new ModCard
        {
            IsPreviewMode = true,
            IsContextMenuEnabled = false,
            DataContext = _previewViewModel
        };
        card.ApplyStyle(ViewModel.CurrentStyle);
        PreviewCardHost.Content = card;
    }

    private void PreviewPage_Click(object sender, RoutedEventArgs e)
    {
        if (_previewViewModel is not null)
            _previewViewModel.CardPage = ReferenceEquals(sender, BrowsePreviewItem) ? ModCardPage.Browse
                : ReferenceEquals(sender, PresetsPreviewItem) ? ModCardPage.Presets : ModCardPage.Selection;
    }

    private void PreviewSample_Click(object sender, RoutedEventArgs e)
    {
        _previewViewModel = null;
        RecreatePreviewCard();
    }

    private async void ChoosePreviewImage_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.Thumbnail,
            SuggestedStartLocation = PickerLocationId.PicturesLibrary
        };
        foreach (string extension in new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" })
            picker.FileTypeFilter.Add(extension);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

        var file = await picker.PickSingleFileAsync();
        if (file is null || RootGrid.XamlRoot is null)
            return;

        _previewImagePath = file.Path;
        ShowPreviewImageItem.IsEnabled = true;
        ShowPreviewImageItem.IsChecked = true;
        UpdatePreviewImage();
    }

    private void ShowPreviewImage_Click(object sender, RoutedEventArgs e) => UpdatePreviewImage();

    private void UpdatePreviewImage()
    {
        if (_previewViewModel is { } preview)
        {
            if (ShowPreviewImageItem.IsChecked && _previewImagePath is { } path)
            {
                if (preview.PreviewImagePaths.Count != 1 || preview.PreviewImagePaths[0] != path)
                    preview.UpdatePreviewImagePaths([path]);
            }
            else if (preview.HasPreviews)
            {
                preview.UpdatePreviewImagePaths([]);
            }
        }
    }

    // ==========================================
    // LEFT SIDEBAR TABS (LAYERS vs ASSETS)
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
    // TREE SELECTION & NAVIGATION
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
            OnElementChanged = ViewModel.NotifyElementModified,
            ConfigureVisibility = section => _ = _modalService.ShowAsync(
                new VisibilityConditionsModalContent(section, _modalService.Close))
        };

        PropertyFrame.Navigate(pageType, navArgs);
    }

    // ==========================================
    // DRAG & DROP PROTECTION & SYNC
    // ==========================================
    private void ElementTreeView_DragItemsStarting(TreeView sender, TreeViewDragItemsStartingEventArgs args)
    {
        foreach (var item in args.Items)
        {
            if (TryExtractTreeItem(item, out var vm)
                && (vm.IsRoot || vm.IsPinned))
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
    // VISIBILITY TOGGLE
    // ==========================================
    private void ToggleVisibilityButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CardLayerTreeItemViewModel itemVm })
        {
            itemVm.ToggleVisibility();
        }
    }

    // ==========================================
    // RIGHT-CLICK CONTEXT MENU ON TREE ITEMS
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

    private void ShowRenameLayerModal(CardLayerTreeItemViewModel layer)
    {
        var element = layer.Model;
        _ = _modalService.ShowAsync(new NameModalContent(
            title: "Rename Layer",
            confirmText: "Rename",
            initialValue: element.DisplayName,
            fieldLabel: "Layer name",
            onConfirm: name =>
            {
                if (element.DisplayName == name)
                    return;

                element.DisplayName = name;
                ViewModel.NotifyElementModified();
                if (ReferenceEquals(_currentEditingElement, element))
                    NavigateToPropertiesPage(element, force: true);
            },
            closeModal: _modalService.CloseAsync));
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

            var renameItem = new MenuFlyoutItem
            {
                Text = "Rename…",
                Icon = new FontIcon { Glyph = "\uE8AC" }
            };
            renameItem.Click += (_, _) => ShowRenameLayerModal(targetItem);
            menu.Items.Add(renameItem);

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
            deleteItem.Click += async (_, _) => await ConfirmDeleteLayerAsync(targetItem);

            menu.Items.Add(duplicateItem);
            menu.Items.Add(deleteItem);
        }

        return menu;
    }

    // ==========================================
    // SAVE & ASSET ACTIONS
    // ==========================================
    private async void SaveMenuItem_Click(object sender, RoutedEventArgs e) => await SaveFromMenuAsync();

    private async void EditorRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.S || !IsKeyDown(VirtualKey.Control) ||
            IsKeyDown(VirtualKey.Shift) || IsKeyDown(VirtualKey.Menu))
        {
            return;
        }

        e.Handled = true;
        if (e.KeyStatus.WasKeyDown || _modalService.IsOpen || _isClosePromptOpen)
            return;

        CommitFocusedField();
        await SaveFromMenuAsync();
    }

    private static bool IsKeyDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    private void CommitFocusedField()
    {
        if (RootGrid.XamlRoot is not { } xamlRoot)
            return;

        AutoSuggestBox? fontPicker = null;
        var element = FocusManager.GetFocusedElement(xamlRoot) as DependencyObject;
        while (element is not null && element != RootGrid)
        {
            switch (element)
            {
                case NumericDragField numeric:
                    numeric.CommitText();
                    return;
                case HexColorField hex:
                    hex.CommitHexText();
                    return;
                case AutoSuggestBox picker:
                    fontPicker = picker;
                    break;
                case TypographySectionControl typography when fontPicker is not null:
                    typography.CommitFont(fontPicker);
                    return;
            }

            element = VisualTreeHelper.GetParent(element);
        }
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => RequestExit();

    private void ExitAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        RequestExit();
    }

    private void RequestExit()
    {
        if (CanCloseEditor())
            Close();
    }

    private async Task SaveFromMenuAsync()
    {
        if (_modalService.IsOpen || _isClosePromptOpen || !ViewModel.HasUnsavedChanges)
            return;

        try
        {
            ViewModel.SaveStyle();
        }
        catch (Exception ex)
        {
            await ShowEditorErrorAsync(ex, "Error Saving Theme");
        }
    }

    private async Task ShowEditorErrorAsync(Exception error, string title)
    {
        if (RootGrid.XamlRoot is not { } xamlRoot)
            return;

        var dialog = new ContentDialog
        {
            Title = title,
            Content = error.Message,
            CloseButtonText = "OK",
            RequestedTheme = RootGrid.ActualTheme,
            XamlRoot = xamlRoot
        };
        await dialog.ShowAsync();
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

        var hwnd = WindowNative.GetWindowHandle(this);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            ViewModel.ImportAsset(file.Path);
            RefreshImageAssetPicker();
        }
    }

    private void RefreshImageAssetPicker()
    {
        if (PropertyFrame.Content is ImagePropertiesPage page)
            page.ViewModel.ImageSection.RefreshAssets();
    }

    private async Task<bool> ConfirmDeleteAsync(string title, string message, string? notice = null)
    {
        if (_modalService.IsOpen || ViewModel.CurrentStyle.IsBuiltIn)
            return false;

        var prompt = new ConfirmModalContent(
            title, message, "Delete", onConfirm: null, closeModal: _modalService.Close,
            notice: notice, focusCancel: true);
        await _modalService.ShowAsync(prompt);
        return prompt.Confirmed;
    }

    private async Task ConfirmDeleteLayerAsync(CardLayerTreeItemViewModel layer)
    {
        var preserved = CardThemeEditorViewModel.SystemDescendants(layer)
            .Select(child => child.DisplayName).ToArray();
        string? notice = preserved.Length == 0 ? null
            : $"{string.Join(", ", preserved)} will move to Card (Root).";
        string message = layer.Children.Any(child => !child.Model.IsSystemElement)
            ? $"Delete “{layer.DisplayName}” and its custom layers?"
            : $"Delete “{layer.DisplayName}”?";

        if (!await ConfirmDeleteAsync("Delete Layer", message, notice))
            return;

        ViewModel.DeleteElement(layer);
        _currentEditingElement = null;
        ElementTreeView.SelectedItem = ViewModel.RootNodes[0];
        NavigateToPropertiesPage(ViewModel.RootNodes[0].Model, force: true);
    }

    private async void DeleteAssetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: CardAssetItemViewModel asset })
            return;

        if (!await ConfirmDeleteAsync("Delete Asset",
            $"Permanently delete “{asset.FileName}” from this theme? Discarding theme changes won’t restore the file."))
            return;

        try
        {
            asset.DeleteAsset();
            RefreshImageAssetPicker();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            await ShowEditorErrorAsync(ex, "Couldn’t Delete Asset");
        }
    }
}

public sealed partial class DefaultPropertiesPage : Page { }
