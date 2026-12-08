using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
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
    internal event EventHandler? PreviewPresentationChanged;

    private double _itemWidth = 250;
    private double _itemHeight = 400;

    private int _selectedIndex = -1;
    public int SelectedIndex => _selectedIndex;
    public int Count => ItemsHost.Children.Count;
    public bool HasImages => ItemsHost.Children.Count > 0;

    private Image? SelectedPreview => _selectedIndex >= 0 && _selectedIndex < Count
        ? ItemsHost.Children[_selectedIndex] as Image
        : null;

    internal bool HasFullyVisiblePreview => SelectedPreview is { Source: BitmapImage { PixelWidth: > 0 } } image &&
        !ReferenceEquals(image, _fadingPreview);

    private readonly List<string> _imagePaths = [];
    private Image? _fadingPreview;
    private Storyboard? _transitionStoryboard;
    private TaskCompletionSource? _transitionCompletion;
    private readonly PreviewImageCacheService _imageCache = App.Services.GetRequiredService<PreviewImageCacheService>();

    public CustomFlipView()
    {
        InitializeComponent();
        Unloaded += (_, _) => CancelTransition();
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

        CancelTransition();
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

    public void SetImages(IReadOnlyList<string> imagePaths, int? selectedIndex = null, bool fadeFirstPreviewOnLoad = false)
    {
        CancelTransition();
        _imagePaths.Clear();
        List<BitmapImage> images = [];

        foreach (string path in imagePaths)
        {
            if (GetCachedImage(path) is BitmapImage image)
            {
                _imagePaths.Add(path);
                images.Add(image);
            }
        }

        ItemsHost.Children.Clear();

        foreach (BitmapImage image in images)
        {
            ItemsHost.Children.Add(CreateImage(image));
        }

        int targetIndex = Count == 0 ? -1 : Math.Clamp(selectedIndex ?? _selectedIndex, 0, Count - 1);
        ItemsTransform.X = -Math.Max(0, targetIndex) * _itemWidth;
        SetCurrentIndex(targetIndex);

        if (fadeFirstPreviewOnLoad && targetIndex == 0 && ItemsHost.Children[0] is Image firstImage)
        {
            var load = _imageCache.GetLoadedPreviewAsync(_imagePaths[0], _itemWidth, _itemHeight);
            if (!load.IsCompleted)
            {
                firstImage.Source = null;
                _ = ShowFirstPreviewWhenLoadedAsync(firstImage, load);
            }
        }
    }

    private async Task ShowFirstPreviewWhenLoadedAsync(
        Image firstImage, Task<(BitmapImage Image, bool FromDiskCache)?> load)
    {
        if (await load is not { } preview ||
            firstImage.Source is not null || !ItemsHost.Children.Contains(firstImage))
        {
            return;
        }

        bool shouldFade = !preview.FromDiskCache && IsLoaded &&
            ReferenceEquals(SelectedPreview, firstImage) && _transitionStoryboard is null;
        Task fade = shouldFade ? FadeInPreviewAsync(firstImage, TimeSpan.FromMilliseconds(100)) : Task.CompletedTask;
        firstImage.Source = preview.Image;
        if (ReferenceEquals(SelectedPreview, firstImage))
            PreviewPresentationChanged?.Invoke(this, EventArgs.Empty);

        await fade;
    }

    public async Task<bool> PreloadPreviewAsync(string path) =>
        await _imageCache.GetLoadedAsync(path, _itemWidth, _itemHeight) is not null;

    internal Task FadeInSelectedPreviewAsync()
    {
        if (_selectedIndex < 0 || _selectedIndex >= Count)
            return Task.CompletedTask;

        Visibility = Visibility.Visible;
        return FadeInPreviewAsync(ItemsHost.Children[_selectedIndex], TimeSpan.FromMilliseconds(200));
    }

    private Task FadeInPreviewAsync(UIElement image, TimeSpan duration)
    {
        var animation = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = duration
        };

        return StartTransitionAsync(image, nameof(Opacity), animation);
    }

    public async Task InsertImageAndSlideAsync(IReadOnlyList<string> imagePaths, int insertIndex)
    {
        int previousIndex = _selectedIndex;
        if (!IsLoaded || Visibility != Visibility.Visible ||
            previousIndex < 0 || previousIndex >= Count ||
            insertIndex < 0 || insertIndex > Count || imagePaths.Count != Count + 1)
        {
            SetImages(imagePaths, insertIndex);
            return;
        }

        var outgoingImage = (Image)ItemsHost.Children[previousIndex];
        int fromIndex = insertIndex <= previousIndex ? previousIndex + 1 : previousIndex;
        var insertedSource = await _imageCache.GetLoadedAsync(imagePaths[insertIndex], _itemWidth, _itemHeight);

        if (previousIndex >= Count || !ReferenceEquals(ItemsHost.Children[previousIndex], outgoingImage))
            return;

        CancelTransition();
        string outgoingPath = imagePaths[fromIndex];
        bool outgoingPathChanged = !string.Equals(_imagePaths[previousIndex], outgoingPath, StringComparison.Ordinal);

        try
        {
            ItemsHost.Children.Insert(insertIndex, CreateImage(insertedSource));
            ItemsTransform.X = -(fromIndex * _itemWidth);
            SetCurrentIndex(fromIndex);

            for (int oldIndex = 0; oldIndex < _imagePaths.Count; oldIndex++)
            {
                int newIndex = oldIndex < insertIndex ? oldIndex : oldIndex + 1;
                string newPath = imagePaths[newIndex];
                if (oldIndex != previousIndex &&
                    !string.Equals(_imagePaths[oldIndex], newPath, StringComparison.Ordinal) &&
                    ItemsHost.Children[newIndex] is Image image)
                {
                    image.Source = GetCachedImage(newPath);
                }
            }

            _imagePaths.Clear();
            _imagePaths.AddRange(imagePaths);
            if (insertedSource is not null && IsLoaded)
                await SelectIndexAsync(insertIndex);
        }
        finally
        {
            // Keep the outgoing bitmap through the slide, then apply any change to its saved path.
            if (outgoingPathChanged && fromIndex < _imagePaths.Count &&
                ReferenceEquals(ItemsHost.Children[fromIndex], outgoingImage) &&
                string.Equals(_imagePaths[fromIndex], outgoingPath, StringComparison.Ordinal))
            {
                outgoingImage.Source = GetCachedImage(outgoingPath);
            }
        }
    }

    private Task SelectIndexAsync(int index)
    {
        if (Count == 0)
            return Task.CompletedTask;

        index = Math.Clamp(index, 0, Count - 1);
        if (_selectedIndex == index)
            return Task.CompletedTask;

        SetCurrentIndex(index);
        return SlideToIndexAsync(index);
    }

    private void SetCurrentIndex(int index)
    {
        if (_selectedIndex == index)
            return;

        _selectedIndex = index;
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Next() => _ = SelectIndexAsync(_selectedIndex + 1);

    public void Previous() => _ = SelectIndexAsync(_selectedIndex - 1);

    private Task SlideToIndexAsync(int index)
    {
        double start = ItemsTransform.X;
        double target = -(index * _itemWidth);
        ItemsTransform.X = target;

        var animation = new DoubleAnimation
        {
            From = start,
            To = target,
            Duration = TimeSpan.FromMilliseconds(180),
            EnableDependentAnimation = true
        };

        return StartTransitionAsync(ItemsTransform, nameof(TranslateTransform.X), animation);
    }

    private Task StartTransitionAsync(DependencyObject target, string propertyName, DoubleAnimation animation)
    {
        CancelTransition();
        var storyboard = new Storyboard { FillBehavior = FillBehavior.Stop };
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _fadingPreview = target as Image;
        _transitionStoryboard = storyboard;
        _transitionCompletion = completion;

        storyboard.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_transitionStoryboard, storyboard))
                return;

            _transitionStoryboard = null;
            _transitionCompletion = null;
            FinishPreviewFade();
            completion.TrySetResult();
        };

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, propertyName);

        storyboard.Children.Add(animation);
        storyboard.Begin();
        return completion.Task;
    }

    private void CancelTransition()
    {
        var storyboard = _transitionStoryboard;
        var completion = _transitionCompletion;
        _transitionStoryboard = null;
        _transitionCompletion = null;
        storyboard?.Stop();
        FinishPreviewFade();
        completion?.TrySetResult();
    }

    private void FinishPreviewFade()
    {
        var preview = _fadingPreview;
        _fadingPreview = null;
        if (preview is not null && ReferenceEquals(SelectedPreview, preview))
            PreviewPresentationChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ReplaceImageAsync(
        IReadOnlyList<string> previousPaths,
        IReadOnlyList<string> imagePaths,
        int index)
    {
        if (index < 0 || index >= Count || imagePaths.Count != Count ||
            !_imagePaths.SequenceEqual(previousPaths, StringComparer.Ordinal) ||
            ItemsHost.Children[index] is not Image currentImage)
        {
            SetImages(imagePaths, index);
            return;
        }

        var replacement = await _imageCache.GetLoadedAsync(imagePaths[index], _itemWidth, _itemHeight);
        if (index >= Count || !ReferenceEquals(ItemsHost.Children[index], currentImage))
            return;

        // Saving can renumber other files. Their stream-backed sources still contain the same images.
        _imagePaths.Clear();
        _imagePaths.AddRange(imagePaths);
        currentImage.Source = replacement;
    }

    public void MoveImage(
        IReadOnlyList<string> previousPaths,
        IReadOnlyList<string> imagePaths,
        int fromIndex,
        int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= Count || toIndex < 0 || toIndex >= Count ||
            Math.Abs(fromIndex - toIndex) != 1 || imagePaths.Count != Count ||
            !_imagePaths.SequenceEqual(previousPaths, StringComparer.Ordinal))
        {
            SetImages(imagePaths, toIndex);
            return;
        }

        CancelTransition();

        // Move the neighbor so the selected image stays attached to the visual tree.
        var neighbor = ItemsHost.Children[toIndex];
        ItemsHost.Children.RemoveAt(toIndex);
        ItemsHost.Children.Insert(fromIndex, neighbor);
        _imagePaths.Clear();
        _imagePaths.AddRange(imagePaths);
        ItemsTransform.X = -(toIndex * _itemWidth);
        SetCurrentIndex(toIndex);
    }

    public async Task RemoveCurrentAsync(IReadOnlyList<string> imagePaths, int removedIndex)
    {
        if (removedIndex < 0 || removedIndex >= Count ||
            !_imagePaths.Where((_, index) => index != removedIndex).SequenceEqual(imagePaths, StringComparer.Ordinal))
        {
            SetImages(imagePaths, removedIndex - 1);
            return;
        }

        var removedImage = ItemsHost.Children[removedIndex];
        if (IsLoaded && Visibility == Visibility.Visible && removedIndex == _selectedIndex && imagePaths.Count > 0)
        {
            int neighborIndex = removedIndex > 0 ? removedIndex - 1 : 1;
            await SlideToIndexAsync(neighborIndex);

            // A rebind may have replaced the children during the slide.
            if (removedIndex >= Count || !ReferenceEquals(ItemsHost.Children[removedIndex], removedImage))
                return;
        }

        ItemsHost.Children.RemoveAt(removedIndex);
        _imagePaths.RemoveAt(removedIndex);

        int targetIndex = Count == 0 ? -1 : Math.Max(0, removedIndex - 1);
        ItemsTransform.X = -Math.Max(0, targetIndex) * _itemWidth;
        SetCurrentIndex(targetIndex);
    }

    private Image CreateImage(BitmapImage? image)
    {
        var preview = new Image
        {
            Width = _itemWidth,
            Height = _itemHeight,
            Stretch = Stretch.UniformToFill
        };
        preview.ImageOpened += OnPreviewImageOpened;
        preview.Source = image;
        return preview;
    }

    private void OnPreviewImageOpened(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(SelectedPreview, sender))
            PreviewPresentationChanged?.Invoke(this, EventArgs.Empty);
    }

    private BitmapImage? GetCachedImage(string imagePath) => _imageCache.Get(imagePath, _itemWidth, _itemHeight);
}
