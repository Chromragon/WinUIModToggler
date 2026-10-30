using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.AppRuntime.Utilities;

internal static class CardStyle2Storage
{
    public const string ManifestFileName = "CardStyle.json";

    public static IReadOnlyDictionary<string, CardStyle2> LoadAll()
    {
        EnsureDefaultStyleExists();

        var styles = new Dictionary<string, CardStyle2>(StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(AppEnvironmentService.CardStyles2FolderPath))
            return styles;

        foreach (var dir in Directory.GetDirectories(AppEnvironmentService.CardStyles2FolderPath))
        {
            try
            {
                var style = LoadFromDirectory(dir);
                styles[style.Id] = style;
            }
            catch
            {
                // Skip invalid directories
            }
        }

        return styles;
    }

    public static CardStyle2 LoadDefaultOrFirst()
    {
        var styles = LoadAll();
        if (styles.TryGetValue("default", out var defaultStyle))
            return defaultStyle;

        if (styles.Values.FirstOrDefault() is { } first)
            return first;

        return CreateDefaultStyle(Path.Combine(AppEnvironmentService.CardStyles2FolderPath, "Default"));
    }

    public static CardStyle2 LoadFromDirectory(string directoryPath)
    {
        string jsonPath = Path.Combine(directoryPath, ManifestFileName);
        CardStyle2 style = File.Exists(jsonPath)
            ? UserWorkspaceStorage.LoadJson<CardStyle2>(jsonPath)
            : CreateDefaultStyle(directoryPath);

        style.FolderPath = directoryPath;
        RefreshAssetsMetadata(style);
        return style;
    }

    public static void Save(CardStyle2 style)
    {
        string folderPath = style.FolderPath;
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            string folderName = string.IsNullOrWhiteSpace(style.DisplayName) ? "Default" : style.DisplayName;
            folderPath = Path.Combine(AppEnvironmentService.CardStyles2FolderPath, folderName);
            style.FolderPath = folderPath;
        }

        Directory.CreateDirectory(folderPath);
        Directory.CreateDirectory(Path.Combine(folderPath, "Assets"));

        string jsonPath = Path.Combine(folderPath, ManifestFileName);
        UserWorkspaceStorage.SaveJson(jsonPath, style);
        RefreshAssetsMetadata(style);
    }

    public static void RefreshAssetsMetadata(CardStyle2 style)
    {
        style.Fonts.Clear();
        style.AssetFiles.Clear();

        if (string.IsNullOrWhiteSpace(style.FolderPath))
            return;

        string assetsPath = Path.Combine(style.FolderPath, "Assets");
        if (!Directory.Exists(assetsPath))
            return;

        foreach (string file in Directory.EnumerateFiles(assetsPath))
        {
            string fileName = Path.GetFileName(file);
            style.AssetFiles.Add(fileName);

            if (file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                style.Fonts[key] = file;
            }
        }
    }

    public static void EnsureDefaultStyleExists()
    {
        Directory.CreateDirectory(AppEnvironmentService.CardStyles2FolderPath);

        string defaultFolder = Path.Combine(AppEnvironmentService.CardStyles2FolderPath, "Default");
        string defaultAssetsFolder = Path.Combine(defaultFolder, "Assets");
        string defaultJsonPath = Path.Combine(defaultFolder, ManifestFileName);

        Directory.CreateDirectory(defaultFolder);
        Directory.CreateDirectory(defaultAssetsFolder);

        string crossSvgPath = Path.Combine(defaultAssetsFolder, "cross.svg");
        if (!File.Exists(crossSvgPath))
        {
            File.WriteAllText(crossSvgPath, CrossSvgContent);
        }

        if (!File.Exists(defaultJsonPath))
        {
            var defaultStyle = CreateDefaultStyle(defaultFolder);
            UserWorkspaceStorage.SaveJson(defaultJsonPath, defaultStyle);
        }
    }

    public static CardStyle2 CreateDefaultStyle(string folderPath)
    {
        var root = new CardRootElement
        {
            Id = "root",
            DisplayName = "Card (Root)",
            Width = 250,
            Height = 400,
            CornerRadius = new CardCornerRadius(10),
            BorderThickness = 2,
            BorderBrush = CardBrushDefinition.CreateSolid("#525C75"),
            Background = CardBrushDefinition.CreateSolid("#0B0B0B"),
            ShadowEnabled = false,
            ShadowTranslation = "0, 0, 16"
        };

        var flipView = new CardSystemElement(CardElementType.FlipView, "FlipView (Preview)")
        {
            Id = "sys-flipview"
        };

        // ZZZ-inspired Placeholder (shown when No Card Preview)
        var placeholder = new CardStackElement(CardStackOrientation.Vertical, "Placeholder")
        {
            Id = "stack-placeholder",
            VisibilityCondition = CardVisibilityCondition.NoCardPreview,
            HorizontalAlignment = CardHorizontalAlignment.Stretch,
            VerticalAlignment = CardVerticalAlignment.Stretch,
            ContentHorizontalAlignment = CardHorizontalAlignment.Center,
            ContentVerticalAlignment = CardVerticalAlignment.Center,
            Margin = new CardSpacingThickness(6),
            CornerRadius = new CardCornerRadius(8),
            BorderThickness = 2,
            BorderBrush = CardBrushDefinition.CreateSolid("#141414"),
            Background = CardBrushDefinition.CreateDiagonalStripes("#1B1B1B", "#222222", spacing: 7.0, opacity: 1.0),
            Spacing = 10
        };

        var placeholderCross = new CardImageElement
        {
            Id = "img-placeholder-cross",
            DisplayName = "Placeholder Cross",
            AssetFileName = "cross.svg",
            Width = 72,
            Height = 72,
            Stretch = "Uniform",
            Opacity = 0.85,
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center
        };

        var placeholderLabel = new CardLabelElement
        {
            Id = "lbl-placeholder-empty",
            DisplayName = "Empty Label",
            BindingSource = CardLabelBindingSource.LiteralText,
            LiteralText = "EMPTY",
            FontFamily = "InpinHongmengti",
            FontSize = 24,
            IsBold = true,
            Foreground = CardBrushDefinition.CreateSolid("#FFFFFF"),
            Opacity = 1.0,
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center
        };

        placeholder.Children.Add(placeholderCross);
        placeholder.Children.Add(placeholderLabel);

        // Frame-based Placeholder (Sibling isolation)
        var framePlaceholder = new CardStackElement(CardStackOrientation.Frame, "Placeholder (Frame)")
        {
            Id = "frame-placeholder",
            VisibilityCondition = CardVisibilityCondition.NoCardPreview,
            HorizontalAlignment = CardHorizontalAlignment.Stretch,
            VerticalAlignment = CardVerticalAlignment.Stretch,
            Margin = new CardSpacingThickness(6),
            IsVisible = false
        };

        var framePlaceholderBg = new CardStackElement(CardStackOrientation.Vertical, "Placeholder Background")
        {
            Id = "stack-frame-placeholder-bg",
            HorizontalAlignment = CardHorizontalAlignment.Stretch,
            VerticalAlignment = CardVerticalAlignment.Stretch,
            CornerRadius = new CardCornerRadius(8),
            BorderThickness = 2,
            BorderBrush = CardBrushDefinition.CreateSolid("#141414"),
            Background = CardBrushDefinition.CreateDiagonalStripes("#1B1B1B", "#222222", spacing: 7.0, opacity: 1.0)
        };

        var framePlaceholderCross = new CardImageElement
        {
            Id = "img-frame-placeholder-cross",
            DisplayName = "Placeholder Cross",
            AssetFileName = "cross.svg",
            Width = 72,
            Height = 72,
            Stretch = "Uniform",
            Opacity = 0.85,
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center,
            Margin = new CardSpacingThickness(0, 0, 0, 42)
        };

        var framePlaceholderLabel = new CardLabelElement
        {
            Id = "lbl-frame-placeholder-empty",
            DisplayName = "Empty Label",
            BindingSource = CardLabelBindingSource.LiteralText,
            LiteralText = "EMPTY",
            FontFamily = "InpinHongmengti",
            FontSize = 24,
            IsBold = true,
            Foreground = CardBrushDefinition.CreateSolid("#FFFFFF"),
            Opacity = 1.0,
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center,
            Margin = new CardSpacingThickness(0, 82, 0, 0)
        };

        framePlaceholder.Children.Add(framePlaceholderBg);
        framePlaceholder.Children.Add(framePlaceholderCross);
        framePlaceholder.Children.Add(framePlaceholderLabel);

        // Top Namespace Badge
        var topBadge = new CardStackElement(CardStackOrientation.Horizontal, "Top Badge")
        {
            Id = "stack-top-badge",
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Top,
            Padding = new CardSpacingThickness(14, 6, 14, 8),
            CornerRadius = new CardCornerRadius(0, 0, 8, 8),
            Background = CardBrushDefinition.CreateLinearGradient("#525C75", "#182337", opacity: 1.0)
        };

        var namespaceLabel = new CardLabelElement
        {
            Id = "lbl-namespace",
            DisplayName = "Namespace Label",
            BindingSource = CardLabelBindingSource.Namespace,
            FontFamily = "InpinHongmengti",
            FontSize = 13,
            Foreground = CardBrushDefinition.CreateSolid("#FFFFFF"),
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center
        };
        topBadge.Children.Add(namespaceLabel);

        // Bottom Info Overlay
        var bottomBar = new CardStackElement(CardStackOrientation.Frame, "Bottom Overlay")
        {
            Id = "stack-bottom-overlay",
            HorizontalAlignment = CardHorizontalAlignment.Stretch,
            VerticalAlignment = CardVerticalAlignment.Bottom,
            Height = 58,
            Padding = new CardSpacingThickness(11, 12, 11, 11),
            Background = CardBrushDefinition.CreateLinearGradient("#525C75", "#182337", opacity: 0.65)
        };

        var modNameRow = new CardStackElement(CardStackOrientation.Horizontal, "Mod Name Row")
        {
            Id = "stack-modname-row",
            HorizontalAlignment = CardHorizontalAlignment.Left,
            VerticalAlignment = CardVerticalAlignment.Top,
            ScaleToFit = true
        };

        var modNameLabel = new CardLabelElement
        {
            Id = "lbl-modname",
            DisplayName = "Mod Name",
            BindingSource = CardLabelBindingSource.ModNameTruncated,
            FontFamily = "InpinHongmengti",
            FontSize = 14,
            IsBold = true,
            Foreground = CardBrushDefinition.CreateSolid("#FFFFFF"),
            HorizontalAlignment = CardHorizontalAlignment.Left,
            VerticalAlignment = CardVerticalAlignment.Center,
            TextLineBounds = CardTextLineBounds.Tight
        };
        modNameRow.Children.Add(modNameLabel);

        var metaRow = new CardStackElement(CardStackOrientation.Horizontal, "Metadata Row")
        {
            Id = "stack-meta-row",
            HorizontalAlignment = CardHorizontalAlignment.Left,
            VerticalAlignment = CardVerticalAlignment.Bottom,
            Spacing = 5,
            ScaleToFit = true
        };

        metaRow.Children.Add(new CardLabelElement
        {
            Id = "lbl-target",
            DisplayName = "Target Name",
            BindingSource = CardLabelBindingSource.TargetDisplayName,
            FontFamily = "InpinHongmengti",
            FontSize = 13,
            Foreground = CardBrushDefinition.CreateSolid("#CDCDCD"),
            TextLineBounds = CardTextLineBounds.Tight
        });

        metaRow.Children.Add(new CardLabelElement
        {
            Id = "lbl-sep",
            DisplayName = "Separator",
            BindingSource = CardLabelBindingSource.LiteralText,
            LiteralText = "|",
            FontFamily = "InpinHongmengti",
            FontSize = 13,
            Foreground = CardBrushDefinition.CreateSolid("#CDCDCD"),
            TextLineBounds = CardTextLineBounds.Tight
        });

        metaRow.Children.Add(new CardLabelElement
        {
            Id = "lbl-author",
            DisplayName = "Author Name",
            BindingSource = CardLabelBindingSource.Author,
            FontFamily = "InpinHongmengti",
            FontSize = 13,
            Foreground = CardBrushDefinition.CreateSolid("#CDCDCD"),
            TextLineBounds = CardTextLineBounds.Tight
        });

        bottomBar.Children.Add(modNameRow);
        bottomBar.Children.Add(metaRow);

        var prevBtn = new CardSystemElement(CardElementType.PrevButton, "Previous Button")
        {
            Id = "sys-prev"
        };
        var nextBtn = new CardSystemElement(CardElementType.NextButton, "Next Button")
        {
            Id = "sys-next"
        };
        var activeBorder = new CardSystemElement(CardElementType.ActiveBorder, "Active Border")
        {
            Id = "sys-activeborder",
            StrokeThickness = 3.0
        };

        root.Children.Add(flipView);
        root.Children.Add(placeholder);
        root.Children.Add(framePlaceholder);
        root.Children.Add(topBadge);
        root.Children.Add(bottomBar);
        root.Children.Add(prevBtn);
        root.Children.Add(nextBtn);
        root.Children.Add(activeBorder);

        var style = new CardStyle2
        {
            Id = "default",
            DisplayName = "Default",
            FolderPath = folderPath,
            Root = root
        };

        RefreshAssetsMetadata(style);
        return style;
    }

    private const string CrossSvgContent = """
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="100" height="100" fill="none">
  <line x1="15" y1="15" x2="85" y2="85" stroke="#121212" stroke-width="12" stroke-linecap="butt" />
  <line x1="85" y1="15" x2="15" y2="85" stroke="#121212" stroke-width="12" stroke-linecap="butt" />
</svg>
""";
}
