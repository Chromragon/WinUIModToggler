using System.Diagnostics;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.AppRuntime.Utilities;

internal static class CardThemeStorage
{
    public const string ManifestFileName = "CardTheme.json";
    private const string LegacyManifestFileName = "CardStyle.json";

    public static bool IsManifestFileName(string name) =>
        string.Equals(name, ManifestFileName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, LegacyManifestFileName, StringComparison.OrdinalIgnoreCase);

    public static string? FindManifestPath(string directoryPath)
    {
        string path = Path.Combine(directoryPath, ManifestFileName);
        if (File.Exists(path))
            return path;

        string legacyPath = Path.Combine(directoryPath, LegacyManifestFileName);
        return File.Exists(legacyPath) ? legacyPath : null;
    }

    public static IReadOnlyDictionary<string, CardTheme> LoadAll(
        string? themesPath = null, Action<StartupProblem>? reportProblem = null)
    {
        var themes = new Dictionary<string, CardTheme>(StringComparer.OrdinalIgnoreCase)
        {
            [CardTheme.DefaultLightId] = LoadBuiltInTheme(CardTheme.DefaultLightId, "Default Light", "DefaultLight"),
            [CardTheme.DefaultDarkId] = LoadBuiltInTheme(CardTheme.DefaultDarkId, "Default Dark", "DefaultDark"),
            [CardTheme.SlateDarkId] = LoadBuiltInTheme(CardTheme.SlateDarkId, "Slate Dark", "SlateDark"),
            [CardTheme.InkDarkId] = LoadBuiltInTheme(CardTheme.InkDarkId, "Ink Dark", "InkDark")
        };

        themesPath ??= AppEnvironmentService.CardThemesFolderPath;
        string[] directories;
        try
        {
            directories = Directory.GetDirectories(themesPath);
        }
        catch (DirectoryNotFoundException)
        {
            return themes;
        }
        catch (Exception ex) when (reportProblem is not null && StartupProblem.IsDataFailure(ex))
        {
            reportProblem(StartupProblem.FromException("Card themes", themesPath, ex));
            return themes;
        }

        foreach (var dir in directories)
        {
            try
            {
                var theme = LoadFromDirectory(dir);
                if (string.IsNullOrWhiteSpace(theme.Id) || !themes.TryAdd(theme.Id, theme))
                    throw new InvalidDataException("The card theme ID is missing, reserved, or duplicated.");
            }
            catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
            {
                reportProblem?.Invoke(StartupProblem.FromException(
                    Path.GetFileName(dir), FindManifestPath(dir) ?? Path.Combine(dir, ManifestFileName), ex));
            }
        }

        return themes;
    }

    private static CardTheme LoadBuiltInTheme(string id, string name, string folderName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "CardThemes", folderName);
        CardTheme theme;
        try
        {
            theme = LoadFromDirectory(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceDataException or InvalidDataException)
        {
            Debug.WriteLine($"Couldn't load built-in theme '{name}': {ex.Message}");
            theme = CreateDefaultTheme(path);
        }

        theme.Id = id;
        theme.DisplayName = name;
        return theme;
    }

    public static CardTheme LoadFromDirectory(string directoryPath)
    {
        string jsonPath = FindManifestPath(directoryPath)
            ?? throw new FileNotFoundException("CardTheme.json was not found.", Path.Combine(directoryPath, ManifestFileName));
        CardTheme theme = UserWorkspaceStorage.LoadJson<CardTheme>(jsonPath);
        if (theme.Root is null)
            throw new InvalidDataException("The card theme has no root element.");

        theme.FolderPath = directoryPath;
        RefreshAssetsMetadata(theme);
        return theme;
    }

    public static void Save(CardTheme theme)
    {
        if (theme.IsBuiltIn)
            throw new InvalidOperationException("Built-in card themes are read-only.");

        string folderPath = theme.FolderPath;
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            string folderName = string.IsNullOrWhiteSpace(theme.DisplayName) ? "Default" : theme.DisplayName;
            folderPath = Path.Combine(AppEnvironmentService.CardThemesFolderPath, folderName);
            theme.FolderPath = folderPath;
        }

        Directory.CreateDirectory(folderPath);
        Directory.CreateDirectory(Path.Combine(folderPath, "Assets"));

        string jsonPath = Path.Combine(folderPath, ManifestFileName);
        UserWorkspaceStorage.SaveJson(jsonPath, theme);
        RefreshAssetsMetadata(theme);
    }

    public static string SerializeComparisonSnapshot(CardTheme theme)
    {
        var snapshot = new CardTheme
        {
            Id = theme.Id,
            DisplayName = string.Empty,
            Root = theme.Root
        };

        return UserWorkspaceStorage.SerializeJson(snapshot);
    }

    public static void RefreshAssetsMetadata(CardTheme theme)
    {
        theme.Fonts.Clear();
        theme.AssetFiles.Clear();

        if (string.IsNullOrWhiteSpace(theme.FolderPath))
            return;

        string assetsPath = Path.Combine(theme.FolderPath, "Assets");
        if (!Directory.Exists(assetsPath))
            return;

        foreach (string file in Directory.EnumerateFiles(assetsPath))
        {
            string fileName = Path.GetFileName(file);
            theme.AssetFiles.Add(fileName);

            if (file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                theme.Fonts[key] = file;
            }
        }
    }

    private static CardTheme CreateDefaultTheme(string folderPath)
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

        // Keep the placeholder behind the preview through its fade.
        var placeholder = new CardStackElement(CardStackOrientation.Vertical, "Placeholder")
        {
            Id = "stack-placeholder",
            VisibilityConditions = [CardVisibilityCondition.NoFullyVisibleCardPreview],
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
            FontFamily = "Segoe UI",
            FontSize = 24,
            IsBold = true,
            Foreground = CardBrushDefinition.CreateSolid("#FFFFFF"),
            Opacity = 1.0,
            HorizontalAlignment = CardHorizontalAlignment.Center,
            VerticalAlignment = CardVerticalAlignment.Center
        };

        placeholder.Children.Add(placeholderCross);
        placeholder.Children.Add(placeholderLabel);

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
            FontFamily = "Segoe UI",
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
            Background = CardBrushDefinition.CreateLinearGradient("#525C75", "#182337", opacity: 0.4)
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
            BindingSource = CardLabelBindingSource.ModName,
            FontFamily = "Segoe UI",
            FontSize = 14,
            IsBold = false,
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
            DisplayName = "Target",
            BindingSource = CardLabelBindingSource.TargetDisplayName,
            FontFamily = "Segoe UI",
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
            FontFamily = "Segoe UI",
            FontSize = 13,
            Foreground = CardBrushDefinition.CreateSolid("#CDCDCD"),
            TextLineBounds = CardTextLineBounds.Tight
        });

        metaRow.Children.Add(new CardLabelElement
        {
            Id = "lbl-author",
            DisplayName = "Author",
            BindingSource = CardLabelBindingSource.Author,
            FontFamily = "Segoe UI",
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
            StrokeThickness = 3.0,
            CornerRadius = 10.0,
            VisibilityConditions = [CardVisibilityCondition.IsEnabled]
        };

        root.Children.Add(flipView);
        root.Children.Add(placeholder);
        root.Children.Add(topBadge);
        root.Children.Add(bottomBar);
        root.Children.Add(prevBtn);
        root.Children.Add(nextBtn);
        root.Children.Add(activeBorder);

        var theme = new CardTheme
        {
            Id = "default",
            DisplayName = "Default",
            FolderPath = folderPath,
            Root = root
        };

        RefreshAssetsMetadata(theme);
        return theme;
    }

}
