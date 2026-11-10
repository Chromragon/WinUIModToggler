using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public sealed class CardStyleManifest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("cardWidth")]
    public double CardWidth { get; set; } = 250;

    [JsonPropertyName("cardHeight")]
    public double CardHeight { get; set; } = 400;

    [JsonPropertyName("cardCornerRadius")]
    public double CardCornerRadius { get; set; } = 8;

    [JsonPropertyName("cardBorderThickness")]
    public double CardBorderThickness { get; set; } = 2;

    [JsonPropertyName("cardActiveBorderThickness")]
    public double CardActiveBroderThickness { get; set; } = 3;

    [JsonPropertyName("cardShadowEnabled")]
    public bool CardShadowEnabled { get; set; } = false;

    [JsonPropertyName("cardShadowTranslation")]
    public string CardShadowTranslation { get; set; } = "0, 0, 16";

    [JsonPropertyName("borderBrushThemeResource")]
    public string? BorderBrushThemeResource { get; set; }

    [JsonPropertyName("borderBrushSolidColor")]
    public string? BorderBrushSolidColor { get; set; }

    [JsonPropertyName("cardGridColumnSpacing")]
    public double CardGridColumnSpacing { get; set; } = 16;

    [JsonPropertyName("cardGridRowSpacing")]
    public double CardGridRowSpacing { get; set; } = 16;

    [JsonPropertyName("cardGridItemsJustification")]
    public string CardGridItemsJustification { get; set; } = "Center";
}

public sealed class CardStyle
{
    public string Id { get; }
    public string DisplayName { get; }
    public string FolderPath { get; }
    public string OverlayPath { get; }
    public string PlaceholderPath { get; }
    public CardStyleManifest Manifest { get; }
    public IReadOnlyDictionary<string, string> Fonts { get; }

    public CardStyle(
        string id,
        string displayName,
        string folderPath,
        string overlayPath,
        string placeholderPath,
        CardStyleManifest manifest,
        IReadOnlyDictionary<string, string> fonts)
    {
        Id = id;
        DisplayName = displayName;
        FolderPath = folderPath;
        OverlayPath = overlayPath;
        PlaceholderPath = placeholderPath;
        Manifest = manifest;
        Fonts = fonts;
    }

    public static CardStyle CreateEmpty() => new(
        id: "default",
        displayName: "Default",
        folderPath: string.Empty,
        overlayPath: string.Empty,
        placeholderPath: string.Empty,
        manifest: new CardStyleManifest(),
        fonts: new Dictionary<string, string>());

    public static CardStyle Load(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            throw new ArgumentException("Folder path cannot be null or empty.", nameof(folderPath));

        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Card style folder not found: {folderPath}");

        var folderName = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "Custom";
        var manifestPath = Path.Combine(folderPath, "style.json");

        CardStyleManifest manifest;

        if (File.Exists(manifestPath))
        {
            try
            {
                var json = File.ReadAllText(manifestPath);
                manifest = JsonSerializer.Deserialize<CardStyleManifest>(json) ?? new CardStyleManifest();
            }
            catch
            {
                manifest = new CardStyleManifest();
            }
        }
        else
        {
            manifest = new CardStyleManifest();
        }

        var id = string.IsNullOrWhiteSpace(manifest.Id) ? folderName : manifest.Id;
        var displayName = string.IsNullOrWhiteSpace(manifest.DisplayName) ? folderName : manifest.DisplayName;

        var overlayPath = Path.Combine(folderPath, "Overlay.xaml");
        var placeholderPath = Path.Combine(folderPath, "Placeholder.xaml");

        var assetsPath = Path.Combine(folderPath, "Assets");
        var fonts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(assetsPath))
        {
            fonts = Directory.EnumerateFiles(assetsPath)
                .Where(path => path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)
                            || path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(
                    path => Path.GetFileNameWithoutExtension(path)!,
                    path => path,
                    StringComparer.OrdinalIgnoreCase);
        }

        return new CardStyle(
            id,
            displayName,
            folderPath,
            overlayPath,
            placeholderPath,
            manifest,
            fonts);
    }
}