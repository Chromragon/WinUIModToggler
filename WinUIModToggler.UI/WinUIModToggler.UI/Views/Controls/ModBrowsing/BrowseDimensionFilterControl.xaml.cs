using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class BrowseDimensionFilterControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial BrowseDimensionFilterViewModel? ViewModel { get; set; }

    private const long SameTokenDebounceMs = 300;

    private BrowseDimensionFilterOptionViewModel? _lastToggledOption;
    private long _lastToggleTime;
    private bool _isUpdatingSelection;
    private IDisposable? _selectionSyncedSubscription;

    public BrowseDimensionFilterControl()
    {
        InitializeComponent();
        ValuesTokenView.Loaded += ValuesTokenView_Loaded;
        ValuesTokenView.PreviewKeyDown += (_, _) => _lastToggledOption = null;
        Unloaded += OnUnloaded;
    }

    private void ValuesTokenView_Loaded(object sender, RoutedEventArgs e)
    {
        _selectionSyncedSubscription?.Dispose();
        _selectionSyncedSubscription = ViewModel?.SelectionSynced.Subscribe(_ =>
        {
            _lastToggledOption = null;
            SyncSelectionFromViewModel();
        });

        SyncSelectionFromViewModel();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _selectionSyncedSubscription?.Dispose();
        _selectionSyncedSubscription = null;
        _lastToggledOption = null;
    }

    private void SyncSelectionFromViewModel()
    {
        if (ViewModel is null || ValuesTokenView.Items.Count == 0)
            return;

        _isUpdatingSelection = true;
        try
        {
            foreach (var option in ViewModel.Options)
            {
                bool shouldBeSelected = ViewModel.IsOptionSelected(option);
                bool isCurrentlySelected = ValuesTokenView.SelectedItems.Contains(option);

                if (shouldBeSelected && !isCurrentlySelected)
                {
                    ValuesTokenView.SelectedItems.Add(option);
                }
                else if (!shouldBeSelected && isCurrentlySelected)
                {
                    ValuesTokenView.SelectedItems.Remove(option);
                }
            }
        }
        finally
        {
            _isUpdatingSelection = false;
        }
    }

    private void ValuesTokenView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelection || ViewModel is null)
            return;

        if (IsRepeatedTokenToggle(e))
        {
            // TokenView has already toggled the chip. Restore it before publishing a filter change.
            SyncSelectionFromViewModel();
            return;
        }

        _isUpdatingSelection = true;
        try
        {
            var allOption = ViewModel.AllOption;
            bool addedAll = e.AddedItems.Contains(allOption);
            bool addedSpecific = e.AddedItems
                .OfType<BrowseDimensionFilterOptionViewModel>()
                .Any(x => !x.IsAll);

            if (addedAll)
            {
                var nonAllSelected = ValuesTokenView.SelectedItems
                    .OfType<BrowseDimensionFilterOptionViewModel>()
                    .Where(x => !x.IsAll)
                    .ToList();

                foreach (var item in nonAllSelected)
                {
                    ValuesTokenView.SelectedItems.Remove(item);
                }
            }
            else if (addedSpecific && ValuesTokenView.SelectedItems.Contains(allOption))
            {
                ValuesTokenView.SelectedItems.Remove(allOption);
            }

            if (ValuesTokenView.SelectedItems.Count == 0)
            {
                ValuesTokenView.SelectedItems.Add(allOption);
            }

            var selectedKeys = ValuesTokenView.SelectedItems
                .OfType<BrowseDimensionFilterOptionViewModel>()
                .Where(x => !x.IsAll)
                .Select(x => x.Key);

            ViewModel.SetSelectedKeys(selectedKeys);
        }
        finally
        {
            _isUpdatingSelection = false;
        }
    }

    private bool IsRepeatedTokenToggle(SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count + e.RemovedItems.Count != 1)
        {
            _lastToggledOption = null;
            return false;
        }

        var option = (e.AddedItems.Count == 1 ? e.AddedItems[0] : e.RemovedItems[0])
            as BrowseDimensionFilterOptionViewModel;
        long now = Environment.TickCount64;
        bool repeated = option is not null && ReferenceEquals(option, _lastToggledOption) &&
            now - _lastToggleTime < SameTokenDebounceMs;

        _lastToggledOption = option;
        _lastToggleTime = now;
        return repeated;
    }
}
