using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Reactive;
using System.Threading.Tasks;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.UI.Utilities;

internal static class SettingsFormFlyout
{
    private static readonly HashSet<Flyout> ActiveSubmissions = [];

    public static Task<bool> SubmitAsync<TFields>(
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
