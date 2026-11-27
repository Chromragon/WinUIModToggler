using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using WinRT;

namespace WinUIModToggler.UI;

internal static class Program
{
    private const string InstanceKey = "WinUIModToggler.MainWindow";
    private static readonly TimeSpan ActivationTimeout = TimeSpan.FromSeconds(10);

    [STAThread]
    private static int Main()
    {
        ComWrappersSupport.InitializeComWrappers();

        var instance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!instance.IsCurrent)
            return RedirectActivation(instance);

        Application.Start(_ =>
        {
            var dispatcher = DispatcherQueue.GetForCurrentThread();
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(dispatcher));

            instance.Activated += (_, _) =>
            {
                dispatcher.TryEnqueue(() => App.MainWindow?.BringToForeground());
            };

            new App();
        });

        return 0;
    }

    private static int RedirectActivation(AppInstance instance)
    {
        try
        {
            var arguments = AppInstance.GetCurrent().GetActivatedEventArgs();
            // Await the WinRT call on a worker so its completion does not depend on the startup STA.
            Task.Run(async () => await instance.RedirectActivationToAsync(arguments))
                .WaitAsync(ActivationTimeout)
                .GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not activate the existing WinUIModToggler window: {ex.Message}");
            return 1;
        }
    }
}
