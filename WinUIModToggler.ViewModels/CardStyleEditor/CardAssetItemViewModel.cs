using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.ViewModels.CardStyleEditor;

public sealed partial class CardAssetItemViewModel : ObservableObject
{
    public string FileName { get; }
    public string AssetTypeLabel { get; }
    public string IconGlyph { get; }
    public Action DeleteAsset { get; }

    public CardAssetItemViewModel(string fileName, Action<string> onDelete)
    {
        FileName = fileName;
        bool isFont = fileName.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                      fileName.EndsWith(".otf", StringComparison.OrdinalIgnoreCase);

        AssetTypeLabel = isFont ? "Font" : "Image / Resource";
        IconGlyph = isFont ? "\uE8D2" : "\uEB9F";
        DeleteAsset = () => onDelete(fileName);
    }
}
