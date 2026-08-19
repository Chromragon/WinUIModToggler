using Microsoft.UI.Dispatching;
using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using WinUIModToggler.UIPrimitives.Extensions;

namespace WinUIModToggler.UI.Services;

public sealed class WinUIScheduler : IUiScheduler
{
    private readonly IScheduler _scheduler;

    public WinUIScheduler()
    {
        var dispatcherQueue = DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException(
                "UI DispatcherQueue is not available.");

        _scheduler = new SynchronizationContextScheduler(
            new DispatcherQueueSynchronizationContext(dispatcherQueue));
    }

    public IObservable<T> ObserveOnUi<T>(IObservable<T> source)
    {
        return source.ObserveOn(_scheduler);
    }
}