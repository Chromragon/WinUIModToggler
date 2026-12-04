using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.UI.Services;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class ClearPreviewCacheModal : UserControl
{
    private readonly GameProfile[] _profiles;
    private readonly PreviewDiskCacheService _diskCache;
    private readonly Func<Task> _close;
    private PreviewCacheProfileOption[] _options = [];
    private bool _isClearing;

    internal ClearPreviewCacheModal(
        IReadOnlyList<GameProfile> profiles, PreviewDiskCacheService diskCache, Func<Task> close)
    {
        _profiles = profiles.OrderBy(profile => profile.Settings.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        _diskCache = diskCache;
        _close = close;
        InitializeComponent();
    }

    private async void Modal_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Modal_Loaded;
        await LoadCacheSizesAsync();
    }

    private async Task LoadCacheSizesAsync()
    {
        var usage = await _diskCache.GetUsageAsync(_profiles);
        foreach (var option in _options)
            option.PropertyChanged -= Option_PropertyChanged;

        _options = usage.Select(entry => new PreviewCacheProfileOption(entry)).ToArray();
        foreach (var option in _options)
            option.PropertyChanged += Option_PropertyChanged;

        ProfileList.ItemsSource = _options;
        ProfileStatus.Text = "No game profiles.";
        ProfileStatus.Visibility = _options.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateClearButton();
    }

    private void Option_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
        UpdateClearButton();

    private void UpdateClearButton()
    {
        var selected = _options.Where(option => option.IsSelected).ToArray();
        ClearButton.IsEnabled = selected.Length > 0 && !_isClearing;
        ClearButton.Content = selected.Length switch
        {
            0 => "Clear",
            1 => $"Clear 1 profile · {PreviewCacheProfileOption.FormatBytes(selected[0].Bytes)}",
            _ => $"Clear {selected.Length} profiles · {PreviewCacheProfileOption.FormatBytes(selected.Sum(option => option.Bytes))}"
        };
    }

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        var profiles = _options.Where(option => option.IsSelected).Select(option => option.Profile).ToArray();
        if (_isClearing || profiles.Length == 0)
            return;

        _isClearing = true;
        IsEnabled = false;
        ClearFeedback.IsOpen = false;

        try
        {
            var failed = await _diskCache.ClearAsync(profiles);
            if (failed.Length == 0)
            {
                await _close();
                return;
            }

            ClearFeedback.Message = string.Join(", ", failed);
            await LoadCacheSizesAsync();
            ClearFeedback.IsOpen = true;
        }
        finally
        {
            _isClearing = false;
            IsEnabled = true;
            UpdateClearButton();
        }
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (!_isClearing)
            await _close();
    }

    private async void Modal_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
            return;

        e.Handled = true;
        if (!_isClearing)
            await _close();
    }
}

public sealed class PreviewCacheProfileOption : ObservableObject
{
    private bool _isSelected;

    internal PreviewCacheProfileOption(PreviewDiskCacheService.ProfileUsage usage)
    {
        Profile = usage.Profile;
        HasFiles = usage.HasFiles;
        Bytes = usage.Bytes ?? 0;
        CacheDescription = usage.Bytes is null ? "Size unavailable"
            : HasFiles ? $"{FormatBytes(Bytes)} cached" : "No cached previews";
    }

    internal GameProfile Profile { get; }
    internal long Bytes { get; }
    public string Name => Profile.Settings.DisplayName;
    public string CacheDescription { get; }
    public bool HasFiles { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    internal static string FormatBytes(long bytes) => bytes switch
    {
        >= 1_000_000_000 => $"{bytes / 1_000_000_000d:0.#} GB",
        >= 1_000_000 => $"{bytes / 1_000_000d:0.#} MB",
        >= 1_000 => $"{bytes / 1_000d:0.#} KB",
        _ => $"{bytes} B"
    };
}
