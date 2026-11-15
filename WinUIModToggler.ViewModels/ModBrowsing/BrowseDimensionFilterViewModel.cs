using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinRT;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.Mods;

[GeneratedBindableCustomProperty]
public sealed partial class BrowseDimensionFilterOptionViewModel
{
    public string Key { get; }
    public string DisplayName { get; }
    public bool IsAll { get; }

    public BrowseDimensionFilterOptionViewModel(
        string key,
        string displayName,
        bool isAll = false)
    {
        Key = key;
        DisplayName = displayName;
        IsAll = isAll;
    }
}

[GeneratedBindableCustomProperty]
public sealed partial class BrowseDimensionFilterViewModel : ObservableObject
{
    private readonly Subject<Unit> _changed = new();
    private readonly Subject<Unit> _selectionSynced = new();
    private readonly HashSet<string> _selectedKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _validKeys;

    public IObservable<Unit> Changed => _changed.AsObservable();
    public IObservable<Unit> SelectionSynced => _selectionSynced.AsObservable();

    public string DimensionKey { get; }
    public string DisplayName { get; }
    public BrowseDimensionFilterOptionViewModel AllOption { get; }
    public ObservableCollection<BrowseDimensionFilterOptionViewModel> Options { get; }

    public IReadOnlySet<string> SelectedKeys => _selectedKeys;
    public bool HasSelection => _selectedKeys.Count > 0;

    public BrowseDimensionFilterViewModel(
        DimensionDefinition dimension,
        IEnumerable<string>? initialSelectedKeys = null)
    {
        DimensionKey = dimension.Key;
        DisplayName = dimension.DisplayName;
        AllOption = new BrowseDimensionFilterOptionViewModel(
            key: "__all__",
            displayName: "All",
            isAll: true);

        var options = new ObservableCollection<BrowseDimensionFilterOptionViewModel>
        {
            AllOption
        };

        var validKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in dimension.Values)
        {
            if (string.IsNullOrWhiteSpace(value.Key) || !validKeys.Add(value.Key))
                continue;

            options.Add(new BrowseDimensionFilterOptionViewModel(
                key: value.Key,
                displayName: value.DisplayName));
        }

        _validKeys = validKeys;
        Options = options;

        if (initialSelectedKeys is not null)
        {
            foreach (var key in initialSelectedKeys)
            {
                if (_validKeys.Contains(key))
                    _selectedKeys.Add(key);
            }
        }
    }

    public bool IsOptionSelected(BrowseDimensionFilterOptionViewModel option)
    {
        return option.IsAll
            ? _selectedKeys.Count == 0
            : _selectedKeys.Contains(option.Key);
    }

    public bool Matches(IReadOnlyDictionary<string, string>? sectionDimensions)
    {
        if (_selectedKeys.Count == 0)
            return true;

        if (sectionDimensions is null ||
            !sectionDimensions.TryGetValue(DimensionKey, out string? assignedValue))
        {
            return false;
        }

        return _selectedKeys.Contains(assignedValue);
    }

    public void SetSelectedKeys(IEnumerable<string> keys)
    {
        var next = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (_validKeys.Contains(key))
                next.Add(key);
        }

        if (_selectedKeys.SetEquals(next))
            return;

        _selectedKeys.Clear();
        foreach (var key in next)
            _selectedKeys.Add(key);

        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedKeys));
        _changed.OnNext(Unit.Default);
    }

    public void Reset()
    {
        if (_selectedKeys.Count == 0)
            return;

        _selectedKeys.Clear();
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedKeys));
        _selectionSynced.OnNext(Unit.Default);
        _changed.OnNext(Unit.Default);
    }
}
