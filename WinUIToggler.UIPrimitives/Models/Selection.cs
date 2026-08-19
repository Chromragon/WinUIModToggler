using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace WinUIModToggler.UIPrimitives.Models;

public sealed partial class Selection<T> : ObservableObject
{
    private readonly Action<T?>? _onSelectionChanged;
    private bool _suppressNotification;

    public ObservableCollection<T> Options { get; } = [];

    [ObservableProperty]
    public partial T? SelectedOption { get; set; }

    public bool HasOptions => Options.Count > 0;

    public Selection(Action<T?>? onSelectionChanged = null)
    {
        _onSelectionChanged = onSelectionChanged;

        Options.CollectionChanged += OnOptionsCollectionChanged;
    }

    partial void OnSelectedOptionChanged(T? value)
    {
        if (_suppressNotification)
            return;

        _onSelectionChanged?.Invoke(value);
    }

    private void OnOptionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasOptions));
    }

    public void SetSelectedOption(T? value)
    {
        _suppressNotification = true;
        SelectedOption = value;
        _suppressNotification = false;
    }
}