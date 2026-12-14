using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Views.Windows;
using WinUIModToggler.UIPrimitives.Extensions;

namespace WinUIModToggler.UI.Services;

public sealed class CardThemeEditorService
{
    private readonly AppRuntimeContext _runtime;
    private readonly Dictionary<string, CardThemeEditorWindow> _openWindows = new(StringComparer.OrdinalIgnoreCase);
    private IDisposable? _themesSubscription;
    private bool _mainWindowHooked;

    public CardThemeEditorService(AppRuntimeContext runtime, IUiScheduler uiScheduler)
    {
        _runtime = runtime;
        _themesSubscription = _runtime.CardThemes
            .ObserveOnUI(uiScheduler)
            .Subscribe(SyncOpenWindowsWithThemes);
    }

    public void OpenEditor(string themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId) ||
            !_runtime.GetCardThemes().TryGetValue(themeId, out var theme) || theme.IsBuiltIn)
            return;

        if (!_mainWindowHooked && App.MainWindow is { } mainWindow)
        {
            _mainWindowHooked = true;
            mainWindow.Closed += OnMainWindowClosed;
        }

        if (_openWindows.TryGetValue(themeId, out var existingWindow))
        {
            if (existingWindow.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter
                {
                    State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized
                } presenter)
            {
                presenter.Restore();
            }

            existingWindow.Activate();
            return;
        }

        var window = new CardThemeEditorWindow(themeId);
        window.ApplyAppMode(App.MainWindow.AppearanceTheme);

        _openWindows[themeId] = window;
        window.Closed += (_, _) => _openWindows.Remove(themeId);
        window.Activate();
    }

    internal bool HasUnsavedChanges => _openWindows.Values.Any(window => window.ViewModel.HasUnsavedChanges);

    internal void CloseOpenEditors()
    {
        foreach (var window in _openWindows.Values.ToArray())
            window.ForceClose();
    }

    internal void ApplyAppMode(ElementTheme theme)
    {
        foreach (var window in _openWindows.Values)
            window.ApplyAppMode(theme);
    }

    internal void RefreshInheritedPreviewAppearance()
    {
        foreach (var window in _openWindows.Values)
            window.RefreshInheritedPreviewAppearance();
    }

    private void SyncOpenWindowsWithThemes(List<AppRuntime.Models.CardTheme> themes)
    {
        if (_openWindows.Count == 0)
            return;

        var byId = themes.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var (themeId, window) in _openWindows.ToList())
        {
            if (!byId.TryGetValue(themeId, out var updatedTheme))
            {
                window.ForceClose();
            }
            else
            {
                window.ViewModel.SyncDisplayName(updatedTheme.DisplayName);
            }
        }
    }

    private void OnMainWindowClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
    {
        _themesSubscription?.Dispose();
        _themesSubscription = null;

        foreach (var window in _openWindows.Values.ToList())
        {
            window.ForceClose();
        }

        _openWindows.Clear();
    }
}
