namespace PadForge.App.Services;

/// <summary>One PadForge per user session. A second launch asks the first one to show its window and exits.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\PadForge.SingleInstance";
    private const string ShowEventName = @"Local\PadForge.Show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly RegisteredWaitHandle? _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent, Action onShowRequested)
    {
        _mutex = mutex;
        _showEvent = showEvent;
        _registration = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => onShowRequested(), null,
            Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Null when another instance already runs (it has been asked to show itself).</summary>
    public static SingleInstance? TryAcquire(Action onShowRequested)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (createdNew) return new SingleInstance(mutex, showEvent, onShowRequested);

        showEvent.Set();
        showEvent.Dispose();
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _showEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
