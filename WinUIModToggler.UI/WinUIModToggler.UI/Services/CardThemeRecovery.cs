using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;

namespace WinUIModToggler.UI.Services;

internal static class CardThemeRecovery
{
    private static readonly Dictionary<(string ThemeId, bool IsCard), CardTheme> Attempted = [];
    private static string? _markerPath;
    private static int _framesRemaining;

    internal static string? GetInterruptedTheme(string workspacePath)
    {
        string workspaceKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(workspacePath.ToUpperInvariant())));
        _markerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ModToggler", "ThemeRecovery", workspaceKey + ".txt");
        try
        {
            return File.ReadAllText(_markerPath);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't read the card theme recovery marker: {ex.Message}");
            return null;
        }
    }

    internal static T Apply<T>(CardTheme theme, Func<CardTheme, T> apply, bool isCard = false)
    {
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        var selected = runtime.GetRenderableCardTheme(theme);
        if (selected.IsBuiltIn)
            return apply(selected);

        TrackAttempt(selected, isCard);
        try
        {
            return apply(selected);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or InvalidDataException or COMException or NotSupportedException or OverflowException
            or NullReferenceException)
        {
            Debug.WriteLine($"Couldn't render card theme '{selected.DisplayName}': {ex}");
            if (runtime.RejectCardTheme(selected.Id))
            {
                App.MainWindow.DispatcherQueue.TryEnqueue(() =>
                {
                    App.MainWindow.ShowStartupNotice("Card theme switched to default",
                        $"Couldn't render {selected.DisplayName}. Built-in cards are in use for this theme.");
                    runtime.RefreshCardThemeSelection();
                });
            }
            return apply(runtime.GetRenderableCardTheme(selected));
        }
    }

    internal static void Retry()
    {
        Attempted.Clear();
        var runtime = App.Services.GetRequiredService<AppRuntimeContext>();
        runtime.RetryCustomCardThemes();
        if (runtime.GetCurrentCardTheme().IsBuiltIn && _framesRemaining == 0)
            ClearMarker();
    }

    private static void TrackAttempt(CardTheme theme, bool isCard)
    {
        var key = (theme.Id, isCard);
        if (_markerPath is not { } path ||
            (Attempted.TryGetValue(key, out var previous) && ReferenceEquals(previous, theme)))
        {
            return;
        }
        Attempted[key] = theme;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, theme.DisplayName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't write the card theme recovery marker: {ex.Message}");
            return;
        }

        if (_framesRemaining == 0)
            CompositionTarget.Rendering += OnRendering;
        _framesRemaining = 2;
    }

    private static void OnRendering(object? sender, object args)
    {
        if (--_framesRemaining > 0)
            return;
        CompositionTarget.Rendering -= OnRendering;
        ClearMarker();
    }

    private static void ClearMarker()
    {
        try
        {
            if (_markerPath is { } path)
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Couldn't clear the card theme recovery marker: {ex.Message}");
        }
    }
}
