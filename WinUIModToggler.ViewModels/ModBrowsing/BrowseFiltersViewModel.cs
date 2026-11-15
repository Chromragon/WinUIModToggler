using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using WinRT;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.Mods;

[GeneratedBindableCustomProperty]
public sealed partial class BrowseFiltersViewModel : ObservableObject
{
    private readonly Subject<Unit> _changed = new();
    private readonly List<IDisposable> _dimensionSubscriptions = [];
    private readonly Dictionary<(string ProfileId, string NamespaceKey), Dictionary<string, HashSet<string>>> _savedSelections =
        new(DimensionScopeComparer.Instance);
    private (string ProfileId, string NamespaceKey)? _activeScope;
    private bool _isResetting;

    public IObservable<Unit> Changed => _changed.AsObservable();

    public ObservableCollection<BrowseDimensionFilterViewModel> DimensionFilters { get; } = [];

    public bool HasDimensionFilters => DimensionFilters.Count > 0;

    public bool HasNoDimensionFilters => DimensionFilters.Count == 0;

    public bool HasActiveFilters => DimensionFilters.Any(d => d.HasSelection);

    public void SyncDimensions(
        string? profileId,
        string? namespaceKey,
        IEnumerable<DimensionDefinition> dimensions)
    {
        foreach (var subscription in _dimensionSubscriptions)
            subscription.Dispose();
        _dimensionSubscriptions.Clear();

        DimensionFilters.Clear();

        _activeScope = !string.IsNullOrWhiteSpace(profileId) && !string.IsNullOrWhiteSpace(namespaceKey)
            ? (profileId, namespaceKey)
            : null;

        Dictionary<string, HashSet<string>>? savedForScope = null;
        if (_activeScope is { } scope)
        {
            _savedSelections.TryGetValue(scope, out savedForScope);
        }

        foreach (var dimension in dimensions)
        {
            if (string.IsNullOrWhiteSpace(dimension.Key))
                continue;

            HashSet<string>? selectedKeys = null;
            savedForScope?.TryGetValue(dimension.Key, out selectedKeys);

            var dimensionVm = new BrowseDimensionFilterViewModel(dimension, selectedKeys);

            _dimensionSubscriptions.Add(dimensionVm.Changed.Subscribe(_ =>
            {
                SaveDimensionSelection(dimensionVm);
                OnPropertyChanged(nameof(HasActiveFilters));
                NotifyChangedIfNotResetting();
            }));

            DimensionFilters.Add(dimensionVm);
        }

        OnPropertyChanged(nameof(HasDimensionFilters));
        OnPropertyChanged(nameof(HasNoDimensionFilters));
        OnPropertyChanged(nameof(HasActiveFilters));
    }

    public bool MatchesDimensions(IReadOnlyDictionary<string, string>? sectionDimensions)
    {
        foreach (var dimension in DimensionFilters)
        {
            if (!dimension.Matches(sectionDimensions))
                return false;
        }

        return true;
    }

    public void Reset()
    {
        if (!HasActiveFilters)
            return;

        _isResetting = true;
        try
        {
            foreach (var dimension in DimensionFilters)
            {
                dimension.Reset();
            }
        }
        finally
        {
            _isResetting = false;
        }

        OnPropertyChanged(nameof(HasActiveFilters));
        _changed.OnNext(Unit.Default);
    }

    private void SaveDimensionSelection(BrowseDimensionFilterViewModel dimensionVm)
    {
        if (_activeScope is not { } scope)
            return;

        if (!_savedSelections.TryGetValue(scope, out var scopeMap))
        {
            if (!dimensionVm.HasSelection)
                return;

            scopeMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            _savedSelections[scope] = scopeMap;
        }

        if (dimensionVm.HasSelection)
        {
            scopeMap[dimensionVm.DimensionKey] = new HashSet<string>(
                dimensionVm.SelectedKeys,
                StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            scopeMap.Remove(dimensionVm.DimensionKey);
            if (scopeMap.Count == 0)
            {
                _savedSelections.Remove(scope);
            }
        }
    }

    private void NotifyChangedIfNotResetting()
    {
        if (!_isResetting)
        {
            _changed.OnNext(Unit.Default);
        }
    }

    private sealed class DimensionScopeComparer : IEqualityComparer<(string ProfileId, string NamespaceKey)>
    {
        public static readonly DimensionScopeComparer Instance = new();

        public bool Equals((string ProfileId, string NamespaceKey) x, (string ProfileId, string NamespaceKey) y)
        {
            return StringComparer.OrdinalIgnoreCase.Equals(x.ProfileId, y.ProfileId) &&
                   StringComparer.OrdinalIgnoreCase.Equals(x.NamespaceKey, y.NamespaceKey);
        }

        public int GetHashCode((string ProfileId, string NamespaceKey) obj)
        {
            return HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ProfileId),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.NamespaceKey));
        }
    }
}
