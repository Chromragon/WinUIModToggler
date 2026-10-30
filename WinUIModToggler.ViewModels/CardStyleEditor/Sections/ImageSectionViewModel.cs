using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Sections;

public sealed partial class ImageSectionViewModel : ObservableObject
{
    private readonly CardImageElement _image;
    private readonly CardStyle2 _style;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    public ObservableCollection<string> AvailableAssets { get; } = [];

    [ObservableProperty]
    public partial string? SelectedAssetFileName { get; set; }

    [ObservableProperty]
    public partial int StretchIndex { get; set; }

    [ObservableProperty]
    public partial double CornerTopLeft { get; set; }

    [ObservableProperty]
    public partial double CornerTopRight { get; set; }

    [ObservableProperty]
    public partial double CornerBottomRight { get; set; }

    [ObservableProperty]
    public partial double CornerBottomLeft { get; set; }

    public ImageSectionViewModel(
        CardImageElement image,
        CardStyle2 style,
        Action onChanged,
        string title = "Image Settings")
    {
        _image = image;
        _style = style;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        RefreshAssets();

        _suppressUpdates = true;
        SelectedAssetFileName = image.AssetFileName;
        StretchIndex = image.Stretch?.ToLowerInvariant() switch
        {
            "uniform" => 1,
            "fill" => 2,
            "none" => 3,
            _ => 0 // UniformToFill
        };
        CornerTopLeft = image.CornerRadius.TopLeft;
        CornerTopRight = image.CornerRadius.TopRight;
        CornerBottomRight = image.CornerRadius.BottomRight;
        CornerBottomLeft = image.CornerRadius.BottomLeft;
        _suppressUpdates = false;
    }

    public void RefreshAssets()
    {
        AvailableAssets.Clear();
        foreach (var asset in _style.AssetFiles)
        {
            if (IsImageFile(asset))
            {
                AvailableAssets.Add(asset);
            }
        }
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

    partial void OnCornerTopLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _image.CornerRadius.TopLeft = value;
        _onChanged();
    }

    partial void OnCornerTopRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _image.CornerRadius.TopRight = value;
        _onChanged();
    }

    partial void OnCornerBottomRightChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _image.CornerRadius.BottomRight = value;
        _onChanged();
    }

    partial void OnCornerBottomLeftChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _image.CornerRadius.BottomLeft = value;
        _onChanged();
    }
}
