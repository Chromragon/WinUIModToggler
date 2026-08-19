using System.Reactive.Linq;

namespace WinUIModToggler.UIPrimitives.Extensions;

public interface IUiScheduler
{
    IObservable<T> ObserveOnUi<T>(IObservable<T> source);
}

public static class RxExtensions
{
    public static IObservable<T> WhereNotNull<T>(this IObservable<T?> source)
        where T : class
    {
        return source
            .Where(x => x is not null)
            .Select(x => x!);
    }

    public static IObservable<T> ThrottleFirst<T>(this IObservable<T> source, TimeSpan duration)
    {
        // Divide the stream into windows triggered by the first element, 
        // then only pluck the very first item from each window.
        return source.Publish(o => o.Window(() => Observable.Timer(duration)))
                     .SelectMany(w => w.Take(1));
    }

    public static IObservable<(T Previous, T Current)> Pairwise<T>(
        this IObservable<T> source)
    {
        return source
            .Buffer(2, 1)
            .Where(buffer => buffer.Count == 2)
            .Select(buffer => (
                Previous: buffer[0],
                Current: buffer[1]));
    }

    public static IObservable<T> ObserveOnUI<T>(
        this IObservable<T> source,
        IUiScheduler uiScheduler)
    {
        return uiScheduler.ObserveOnUi(source);
    }
}
