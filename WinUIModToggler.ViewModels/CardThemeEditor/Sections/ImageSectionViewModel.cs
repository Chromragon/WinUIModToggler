using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class ImageSectionViewModel : ObservableObject
{
    private readonly CardImageElement _image;
    private readonly CardTheme _style;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public ObservableCollection<string> AvailableAssets { get; } = [];
    public bool HasImageAssets => AvailableAssets.Count > 0;
    public string AssetPlaceholder => HasImageAssets ? "Select image asset..." : "No image assets";

    [ObservableProperty]
    public partial string? SelectedAssetFileName { get; set; }

    [ObservableProperty]
    public partial int StretchIndex { get; set; }

    public ImageSectionViewModel(
        CardImageElement image,
        CardTheme style,
        Action onChanged,
        string title = "Image Settings")
    {
        _image = image;
        _style = style;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        RefreshAssets();

        _suppressUpdates = true;
        StretchIndex = image.Stretch?.ToLowerInvariant() switch
        {
            "uniform" => 1,
            "fill" => 2,
            "none" => 3,
            _ => 0 // UniformToFill
        };
        _suppressUpdates = false;
    }

    public void RefreshAssets()
    {
        _suppressUpdates = true;
        try
        {
            AvailableAssets.Clear();
            foreach (var asset in _style.AssetFiles)
            {
                if (IsImageFile(asset))
                    AvailableAssets.Add(asset);
            }

            SelectedAssetFileName = AvailableAssets.FirstOrDefault(asset =>
                string.Equals(asset, _image.AssetFileName, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _suppressUpdates = false;
        }

        OnPropertyChanged(nameof(HasImageAssets));
        OnPropertyChanged(nameof(AssetPlaceholder));
    }

    private static bool IsImageFile(string fileName)
    {
        return fileName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
    }

    partial void OnSelectedAssetFileNameChanged(string? value)
    {
        if (_suppressUpdates) return;
        _image.AssetFileName = string.IsNullOrWhiteSpace(value) ? null : value;
        _onChanged();
    }

    partial void OnStretchIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0) return;
        _image.Stretch = value switch
        {
            1 => "Uniform",
            2 => "Fill",
            3 => "None",
            _ => "UniformToFill"
        };
        _onChanged();
    }
}
