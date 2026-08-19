using Microsoft.UI.Dispatching;
using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

namespace WinUIModToggler.UI.Extensions;

public static class RxWinUIExtensions
{
    public static IObservable<T> ObserveOnWinUI<T>(this IObservable<T> source)
    {
        // Get the DispatcherQueue for the thread this method is called on (the UI thread)
        var dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        if (dispatcherQueue == null)
            throw new InvalidOperationException("DispatcherQueue is not initialized on this thread.");

        // Turn the DispatcherQueue into an Rx Scheduler
        var scheduler = new SynchronizationContextScheduler(
            new DispatcherQueueSynchronizationContext(dispatcherQueue)
        );

        return source.ObserveOn(scheduler);
    }
}