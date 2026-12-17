using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reactive;
using System.Threading.Tasks;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.UI.Utilities;

public static class SettingsFormFlyout
{
    private static readonly HashSet<Flyout> ActiveSubmissions = [];

    public static readonly DependencyProperty UseWindowAccentProperty = DependencyProperty.RegisterAttached(
        "UseWindowAccent", typeof(bool), typeof(SettingsFormFlyout),
        new PropertyMetadata(false, OnUseWindowAccentChanged));

    private static readonly DependencyProperty AccentResourcesProperty = DependencyProperty.RegisterAttached(
        "AccentResources", typeof(ResourceDictionary), typeof(SettingsFormFlyout), new PropertyMetadata(null));

    public static bool GetUseWindowAccent(FrameworkElement element) => (bool)element.GetValue(UseWindowAccentProperty);

    public static void SetUseWindowAccent(FrameworkElement element, bool value) =>
        element.SetValue(UseWindowAccentProperty, value);

    private static void OnUseWindowAccentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not FrameworkElement element)
            return;

        if (element.GetValue(AccentResourcesProperty) is ResourceDictionary previousResources)
        {
            element.Resources.MergedDictionaries.Remove(previousResources);
            element.ClearValue(AccentResourcesProperty);
        }

        if (args.NewValue is true && App.MainWindow is { } window)
        {
            var resources = new ResourceDictionary();
            window.Palette.AttachAccentResources(resources);
            element.Resources.MergedDictionaries.Add(resources);
            element.SetValue(AccentResourcesProperty, resources);
        }
    }

    public static Task<bool> SubmitAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TFields>(
        FormGroup<TFields, Unit> form, Flyout flyout, Button submitButton, InfoBar error)
        where TFields : class
    {
        return form.CanSubmit
            ? RunAsync(() => form.SubmitAsync(), flyout, submitButton, error, () => form.CanSubmit)
            : Task.FromResult(false);
    }

    public static async Task<bool> RunAsync(
        Func<Task> action, Flyout flyout, Button submitButton, InfoBar error, Func<bool>? canSubmit = null)
    {
        if (!ActiveSubmissions.Add(flyout))
            return false;

        error.IsOpen = false;
        try
        {
            submitButton.IsEnabled = false;
            await action();
            flyout.Hide();
            return true;
        }
        catch (Exception ex)
        {
            error.Message = ex.Message;
            error.IsOpen = true;
            return false;
        }
        finally
        {
            ActiveSubmissions.Remove(flyout);
            submitButton.IsEnabled = canSubmit?.Invoke() ?? true;
        }
    }
}
