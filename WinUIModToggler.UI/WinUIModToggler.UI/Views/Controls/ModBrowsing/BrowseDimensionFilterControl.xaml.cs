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

    private bool _isUpdatingSelection;
    private IDisposable? _selectionSyncedSubscription;

    public BrowseDimensionFilterControl()
    {
        InitializeComponent();
        ValuesTokenView.Loaded += ValuesTokenView_Loaded;
        Unloaded += OnUnloaded;
    }

    private void ValuesTokenView_Loaded(object sender, RoutedEventArgs e)
    {
        _selectionSyncedSubscription?.Dispose();
        _selectionSyncedSubscription = ViewModel?.SelectionSynced.Subscribe(_ => SyncSelectionFromViewModel());

        SyncSelectionFromViewModel();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _selectionSyncedSubscription?.Dispose();
        _selectionSyncedSubscription = null;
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
}
