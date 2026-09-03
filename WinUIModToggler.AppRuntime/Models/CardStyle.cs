public sealed class CardStyle
{
    public string Name { get; }
    public string FolderPath { get; }
    public string OverlayPath { get; }
    public string PlaceholderPath { get; }
    public IReadOnlyDictionary<string, string> Fonts { get; }

    private CardStyle(
        string name,
        string folderPath,
        string overlayPath,
        string placeholderPath,
        IReadOnlyDictionary<string, string> fonts)
    {
        Name = name;
        FolderPath = folderPath;
        OverlayPath = overlayPath;
        PlaceholderPath = placeholderPath;
        Fonts = fonts;
    }

    public static CardStyle Load(string folderPath)
    {
        var name = Path.GetFileName(folderPath);

        var assetsPath = Path.Combine(folderPath, "Assets");

        var fonts = Directory.EnumerateFiles(assetsPath)
            .Where(path => path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)
                        || path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                path => Path.GetFileNameWithoutExtension(path)!,
                path => path,
                StringComparer.OrdinalIgnoreCase);

        return new CardStyle(
            name,
            folderPath,
            Path.Combine(folderPath, "Overlay.xaml"),
            Path.Combine(folderPath, "Placeholder.xaml"),
            fonts);
    }
}