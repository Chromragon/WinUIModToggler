using Microsoft.Extensions.DependencyInjection;
using ColorPickerButton = CommunityToolkit.WinUI.Controls.ColorPickerButton;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.Linq;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Behaviors;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.Common;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.UI.Views.Pages.Settings;

public sealed partial class ColorPresetsPage : Page
{
    private readonly AppRuntimeContext _runtime = App.Services.GetRequiredService<AppRuntimeContext>();

    public ColorPresetsPage()
    {
        InitializeComponent();
        LoadPresets();
        ActualThemeChanged += (_, _) => LoadPresets();
    }

    private void Add_Click(object sender, RoutedEventArgs e) =>
        ShowNameFlyout(AddPreset, "New color preset", "Preset name", "", CreatePreset);

    private AppColorPreset CreatePreset(string name)
    {
        bool light = ActualTheme == ElementTheme.Light;
        return new AppColorPreset(NewId(), name)
        {
            Tint = "000000",
            TintAlpha = 0,
            FillLayer = AppColorPalette.Hex(AppColorPalette.DefaultFill(light)),
            OverrideLayer = AppColorPalette.Hex(AppColorPalette.DefaultOverride(light))
        };
    }

    private void LoadPresets(string? revealPresetId = null)
    {
        PresetList.Children.Clear();
        foreach (var preset in _runtime.GetColorPresets().Where(preset => preset.Id != AppColorPreset.DefaultId)
            .OrderBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var card = BuildPreset(preset);
            if (preset.Id == revealPresetId)
                card.Loaded += RevealPreset;
            PresetList.Children.Add(card);
        }
    }

    private static void RevealPreset(object sender, RoutedEventArgs e)
    {
        var card = (SettingsExpander)sender;
        card.Loaded -= RevealPreset;
        card.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = true });
    }

    private SettingsExpander BuildPreset(AppColorPreset preset)
    {
        var body = new StackPanel();
        var card = new SettingsExpander { Header = preset.Name, ExpandedContent = body };
        var more = new Button
        {
            Width = 36, Height = 32, Padding = new Thickness(0),
            Content = new FontIcon { Glyph = "\uE712", FontSize = 14 }
        };
        AutomationProperties.SetName(more, $"Options for {preset.Name}");
        ToolTipService.SetToolTip(more, "Preset options");
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        menu.Items.Add(MenuItem("Rename", "\uE70F", () => ShowNameFlyout(more, "Rename preset", "Preset name", preset.Name,
            name => ReadPreset(preset.Id) with { Name = name }, preset.Id)));
        menu.Items.Add(MenuItem("Duplicate", "\uE8C8", () => ShowNameFlyout(more, "Duplicate preset", "New preset name", "",
            name => ReadPreset(preset.Id) with { Id = NewId(), Name = name })));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("Delete", "\uE74D", () => ShowDeleteFlyout(more, preset.Id)));
        more.Flyout = menu;
        card.HeaderContent = more;

        bool light = ActualTheme == ElementTheme.Light;
        var systemColors = new UISettings();
        AddSwatch(body, preset, "Background tint", AppColorPalette.ResolveTint,
            (p, color) => p with { Tint = AppColorPalette.Hex(color), TintAlpha = color.A });
        AddSwatch(body, preset, "Accent color",
            p => AppColorPalette.ResolveAccent(p, light, systemColors),
            (p, color) => p with { Accent = AppColorPalette.Hex(color) }, isAccent: true);
        AddSwatch(body, preset, "Fill layer tint",
            p => AppColorPalette.ResolveLayer(p.FillLayer, p.FillLayerAlpha, AppColorPalette.DefaultFill(light), light),
            (p, color) => p with { FillLayer = AppColorPalette.Hex(color), FillLayerAlpha = color.A },
            description: "For layers that keep active mods");
        AddSwatch(body, preset, "Override layer tint",
            p => AppColorPalette.ResolveLayer(p.OverrideLayer, p.OverrideLayerAlpha, AppColorPalette.DefaultOverride(light), light),
            (p, color) => p with { OverrideLayer = AppColorPalette.Hex(color), OverrideLayerAlpha = color.A },
            description: "For layers that replace conflicting mods");
        return card;
    }

    private void AddSwatch(Panel body, AppColorPreset preset, string title, Func<AppColorPreset, Color> read,
        Func<AppColorPreset, Color, AppColorPreset> update, bool isAccent = false, string description = "")
    {
        var button = new ColorPickerButton
        {
            ColorPickerStyle = (Style)Resources[isAccent ? "OpaqueColorPickerStyle" : "PresetColorPickerStyle"],
            FlyoutPresenterStyle = (Style)Resources["PresetColorFlyoutStyle"],
            SelectedColor = read(preset),
            IsEnabled = !isAccent || !preset.IsSystemAccent
        };
        AutomationProperties.SetName(button, $"Edit {title}");
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (isAccent)
        {
            var systemAccent = new CheckBox
            {
                Content = "Use system accent", MinWidth = 0, IsChecked = preset.IsSystemAccent
            };
            systemAccent.Click += (_, _) =>
            {
                var current = ReadPreset(preset.Id);
                var updated = current with { UseSystemAccent = systemAccent.IsChecked == true };
                if (!TrySave(() => _runtime.SaveColorPreset(updated)))
                {
                    systemAccent.IsChecked = current.IsSystemAccent;
                    return;
                }
                button.SelectedColor = read(updated);
                button.IsEnabled = !updated.IsSystemAccent;
            };
            content.Children.Add(systemAccent);
        }
        content.Children.Add(button);
        body.Children.Add(new SettingsCard
        {
            Header = title, Description = description, MinHeight = 52, Padding = new Thickness(58, 8, 44, 8),
            BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(0),
            CardContent = content
        });

        button.Loaded += HookPicker;

        void HookPicker(object sender, RoutedEventArgs args)
        {
            button.Loaded -= HookPicker;
            button.ApplyTemplate();
            if (button.Flyout is not { } flyout)
                return;

            flyout.Closed += (_, _) =>
            {
                var current = ReadPreset(preset.Id);
                var previous = read(current);
                if (button.SelectedColor != previous &&
                    !TrySave(() => _runtime.SaveColorPreset(update(current, button.SelectedColor))))
                    button.SelectedColor = previous;
            };
        }
    }

    private void ShowNameFlyout(FrameworkElement anchor, string title, string header, string initial,
        Func<string, AppColorPreset> makePreset, string? renamedPresetId = null)
    {
        var flyout = CreateFlyout(title, out var panel);
        var name = new TextBox { Header = header, Text = initial };
        var button = CreateAction("Save");
        button.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];
        var error = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false };
        var required = Validators.Required("Enter a preset name.");
        var unique = Validators.Unique(
            () => _runtime.GetColorPresets().Where(preset => preset.Id != renamedPresetId).Select(preset => preset.Name),
            "A color preset with this name already exists.");

        bool ValidateName(bool showError)
        {
            string candidate = name.Text.Trim();
            string? message = required(candidate) ?? unique(candidate);
            button.IsEnabled = message is null;
            error.Message = message is null ? "" : SettingsFlyoutInfoBarPolicy.FormatErrors([message]);
            error.IsOpen = showError && message is not null;
            return button.IsEnabled;
        }

        ValidateName(showError: false);
        name.TextChanged += (_, _) => ValidateName(showError: true);
        panel.Children.Add(name);
        panel.Children.Add(error);
        panel.Children.Add(button);
        button.Click += (_, _) =>
        {
            if (!button.IsEnabled || !ValidateName(showError: true))
                return;

            button.IsEnabled = false;
            try
            {
                var preset = makePreset(name.Text.Trim());
                _runtime.SaveColorPreset(preset);
                flyout.Closed += (_, _) => LoadPresets(renamedPresetId is null ? preset.Id : null);
                flyout.Hide();
            }
            catch (Exception ex)
            {
                error.Message = ex.Message;
                error.IsOpen = true;
                button.IsEnabled = true;
            }
        };
        flyout.ShowAt(anchor);
    }

    private void ShowDeleteFlyout(FrameworkElement anchor, string id)
    {
        var flyout = CreateFlyout("Delete color preset?", out var panel);
        panel.Children.Add(new TextBlock { Text = $"Remove {ReadPreset(id).Name}? App modes using it will switch to Default, and profiles using it will follow the app setting.",
            TextWrapping = TextWrapping.Wrap });
        var delete = CreateAction("Delete preset");
        panel.Children.Add(delete);
        delete.Click += (_, _) =>
        {
            if (TrySave(() => _runtime.DeleteColorPreset(id)))
            {
                flyout.Hide();
                LoadPresets();
            }
        };
        flyout.ShowAt(anchor);
    }

    private bool TrySave(Action save)
    {
        PageFeedback.IsOpen = false;
        try
        {
            save();
            return true;
        }
        catch (Exception ex)
        {
            PageFeedback.Message = ex.Message;
            PageFeedback.IsOpen = true;
            return false;
        }
    }

    private AppColorPreset ReadPreset(string id) => _runtime.GetColorPresets().First(preset => preset.Id == id);
    private static string NewId() => Guid.NewGuid().ToString("N");

    private static MenuFlyoutItem MenuItem(string text, string glyph, Action action)
    {
        var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        item.Click += (_, _) => action();
        return item;
    }

    private static Flyout CreateFlyout(string title, out StackPanel panel)
    {
        panel = new StackPanel { Width = 288, Spacing = 10 };
        SettingsFormFlyout.SetUseWindowAccent(panel, true);
        panel.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        return new Flyout { Content = panel, Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
    }

    private static Button CreateAction(string label) => new()
    {
        Content = label, HorizontalAlignment = HorizontalAlignment.Right,
        Style = (Style)Application.Current.Resources["AccentButtonStyle"]
    };
}
