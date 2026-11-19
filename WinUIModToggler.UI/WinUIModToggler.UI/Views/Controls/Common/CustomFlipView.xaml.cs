using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Foundation;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class CustomFlipView : UserControl
{
    public event EventHandler? SelectedIndexChanged;

    private double _itemWidth = 250;
    private double _itemHeight = 400;

    private int _selectedIndex = -1;
    public int SelectedIndex => _selectedIndex;
    public int Count => ItemsHost.Children.Count;
    public bool HasImages => ItemsHost.Children.Count > 0;

    private List<string> _imagePaths = [];

    public CustomFlipView()
    {
        InitializeComponent();
        UpdateClip();
    }

    public void SetViewportSize(double width, double height)
    {
        double nextWidth = IsPositive(width) ? width : 250;
        double nextHeight = IsPositive(height) ? height : 400;

        bool sizeChanged = Math.Abs(_itemWidth - nextWidth) > 0.01 ||
                           Math.Abs(_itemHeight - nextHeight) > 0.01;

        _itemWidth = nextWidth;
        _itemHeight = nextHeight;

        UpdateClip();

        if (!sizeChanged)
            return;

        for (int i = 0; i < ItemsHost.Children.Count && i < _imagePaths.Count; i++)
        {
            if (ItemsHost.Children[i] is Image img)
            {
                img.Width = _itemWidth;
                img.Height = _itemHeight;
                img.Source = GetCachedImage(_imagePaths[i]);
            }
        }

        if (_selectedIndex >= 0)
        {
            ItemsTransform.X = -(_selectedIndex * _itemWidth);
        }
    }

    private void UpdateClip()
    {
        Clip = new RectangleGeometry
        {
            Rect = new Rect(0, 0, _itemWidth, _itemHeight)
        };
    }

    private static bool IsPositive(double value) =>
        !double.IsNaN(value) && !double.IsInfinity(value) && value > 0;

    public void AddImage(string imagePath)
    {
        ItemsHost.Children.Add(CreateImage(imagePath));
        _imagePaths.Add(imagePath);
    }

    public void SetImages(IReadOnlyList<string> imagePaths)
    {
        _imagePaths = imagePaths.ToList();

        List<BitmapImage> images = [];

        foreach (string path in _imagePaths)
        {
            if (GetCachedImage(path) is BitmapImage image)
                images.Add(image);
        }

        ItemsHost.Children.Clear();

        foreach (BitmapImage image in images)
        {
            ItemsHost.Children.Add(CreateImage(image));
        }

        if (Count == 0)
        {
            SetCurrentIndex(-1);
            ItemsTransform.X = 0;
            return;
        }

        int targetIndex = _selectedIndex >= 0 ? Math.Clamp(_selectedIndex, 0, Count - 1) : 0;
        SetCurrentIndex(targetIndex);
        ItemsTransform.X = -(targetIndex * _itemWidth);
    }

    public void SetSelectedIndex(int index)
    {
        if (Count == 0)
        {
            SetCurrentIndex(-1);
            return;
        }

        index = Math.Clamp(index, 0, Count - 1);

        if (_selectedIndex == index)
            return;

        SetCurrentIndex(index);

        AnimateToIndex(index);
    }

    private void SetCurrentIndex(int index)
    {
        if (_selectedIndex == index)
            return;

        _selectedIndex = index;
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Next()
    {
        SetSelectedIndex(_selectedIndex + 1);
    }

    public void Previous()
    {
        SetSelectedIndex(_selectedIndex - 1);
    }

    private void AnimateToIndex(
    int index,
    Action? completed = null)
    {
        double target = -(index * _itemWidth);

        Storyboard storyboard = new();

        DoubleAnimation animation = new()
        {
            To = target,
            Duration = TimeSpan.FromMilliseconds(180),
            EnableDependentAnimation = true
        };

        storyboard.Completed += (_, _) => completed?.Invoke();

        Storyboard.SetTarget(animation, ItemsTransform);
        Storyboard.SetTargetProperty(animation, nameof(TranslateTransform.X));

        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    public void RemoveCurrent()
    {
        if (_selectedIndex < 0 || _selectedIndex >= Count)
            return;

        int removedIndex = _selectedIndex;

        if (Count == 1)
        {
            ItemsHost.Children.Clear();
            _imagePaths.Clear();

            SetCurrentIndex(-1);
            ItemsTransform.X = 0;

            return;
        }

        // Prefer previous item. If removing first item, use next item.
        int targetIndex = removedIndex > 0
            ? removedIndex - 1
            : 1;

        AnimateToIndex(targetIndex, () =>
        {
            ItemsHost.Children.RemoveAt(removedIndex);
            _imagePaths.RemoveAt(removedIndex);

            // Fix index after removal.
            SetCurrentIndex(removedIndex == 0
                ? 0
                : targetIndex);

            // Wait for StackPanel layout update.
            DispatcherQueue.TryEnqueue(() =>
            {
                ItemsTransform.X = -(_selectedIndex * _itemWidth);
            });
        });
    }

    private Image CreateImage(string imagePath) => CreateImage(GetCachedImage(imagePath));

    private Image CreateImage(BitmapImage? image)
    {
        return new Image
        {
            Width = _itemWidth,
            Height = _itemHeight,
            Stretch = Stretch.UniformToFill,
            Source = image
        };
    }

    private BitmapImage? GetCachedImage(string imagePath)
    {
        return App.Services
            .GetRequiredService<PreviewImageCacheService>()
            .Get(imagePath, _itemWidth, _itemHeight);
    }

    public async void InsertBeforeCurrent(string imagePath)
    {
        if (_selectedIndex < 0)
        {
            AddImage(imagePath);
            SetSelectedIndex(Count - 1);
            return;
        }

        int oldIndex = _selectedIndex;

        ItemsHost.Children.Insert(oldIndex, CreateImage(imagePath));
        _imagePaths.Insert(oldIndex, imagePath);

        // Keep showing the old image.
        // Since the old image moved to oldIndex + 1,
        // shift viewport one item to the right temporarily.
        ItemsTransform.X = -((oldIndex + 1) * _itemWidth);

        await Task.Delay(16);

        // Now slide back to the inserted image.
        SetCurrentIndex(oldIndex);

        AnimateToIndex(oldIndex);
    }

    public void InsertAfterCurrent(string imagePath)
    {
        if (_selectedIndex < 0)
        {
            AddImage(imagePath);
            SetSelectedIndex(Count - 1);
            return;
        }

        int insertIndex = _selectedIndex + 1;

        ItemsHost.Children.Insert(insertIndex, CreateImage(imagePath));
        _imagePaths.Insert(insertIndex, imagePath);

        // Newly inserted image becomes current.
        AnimateToIndex(insertIndex, () =>
        {
            SetCurrentIndex(insertIndex);
        });
    }

    public void ReplaceCurrent(string imagePath)
    {
        if (_selectedIndex < 0)
            return;

        _imagePaths[_selectedIndex] = imagePath;

        ItemsHost.Children[_selectedIndex] = CreateImage(imagePath);
    }
}
