using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class CustomFlipView : UserControl
{
    public event EventHandler? SelectedIndexChanged;

    private const double ItemWidth = 250;

    private int _selectedIndex = -1;
    public int SelectedIndex => _selectedIndex;
    public int Count => ItemsHost.Children.Count;
    public bool HasImages => ItemsHost.Children.Count > 0;

    private List<string> _imagePaths = [];

    public CustomFlipView()
    {
        InitializeComponent();
    }

    public void ClearImages()
    {
        ItemsHost.Children.Clear();
    }

    public void AddImage(string imagePath)
    {
        ItemsHost.Children.Add(CreateImage(imagePath));
        _imagePaths.Add(imagePath);
    }

    public void SetImages(IReadOnlyList<string> imagePaths)
    {
        if (_imagePaths.SequenceEqual(imagePaths) && ItemsHost.Children.Count == imagePaths.Count)
        {
            return;
        }

        _imagePaths = imagePaths.ToList();

        ItemsHost.Children.Clear();

        foreach (string path in _imagePaths)
        {
            ItemsHost.Children.Add(CreateImage(path));
        }

        if (Count == 0)
        {
            SetCurrentIndex(-1);
            ItemsTransform.X = 0;
            return;
        }

        int targetIndex = _selectedIndex >= 0 ? Math.Clamp(_selectedIndex, 0, Count - 1) : 0;
        SetCurrentIndex(targetIndex);
        ItemsTransform.X = -(targetIndex * ItemWidth);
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
        double target = -(index * ItemWidth);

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
                ItemsTransform.X = -(_selectedIndex * ItemWidth);
            });
        });
    }

    private Image CreateImage(string imagePath)
    {
        return new Image
        {
            Width = 250,
            Height = 400,
            Stretch = Stretch.UniformToFill,
            Source = App.Services.GetRequiredService<PreviewImageCacheService>().Get(imagePath)!.Image
        };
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
        ItemsTransform.X = -((oldIndex + 1) * ItemWidth);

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
