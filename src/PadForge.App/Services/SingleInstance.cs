namespace PadForge.App.Services;

/// <summary>
/// One PadForge per user session. A second launch asks the first one to show its window and exits;
/// <c>PadForge.exe --exit</c> asks it to quit cleanly (used by the installer and dev scripts instead of killing the
/// process, which would leave a dead icon in the tray).
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string ExitArg = "--exit";

    private const string MutexName = @"Local\PadForge.SingleInstance";
    private const string ShowEventName = @"Local\PadForge.Show";
    private const string ExitEventName = @"Local\PadForge.Exit";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly EventWaitHandle _exitEvent;
    private readonly RegisteredWaitHandle _showRegistration;
    private readonly RegisteredWaitHandle _exitRegistration;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent, EventWaitHandle exitEvent, Action onShowRequested,
        Action onExitRequested)
    {
        _mutex = mutex;
        _showEvent = showEvent;
        _exitEvent = exitEvent;
        _showRegistration = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => onShowRequested(), null,
            Timeout.Infinite, executeOnlyOnce: false);
        _exitRegistration = ThreadPool.RegisterWaitForSingleObject(_exitEvent, (_, _) => onExitRequested(), null,
            Timeout.Infinite, executeOnlyOnce: true);
    }

    /// <summary>Null when another instance already runs (it has been asked to show itself).</summary>
    public static SingleInstance? TryAcquire(Action onShowRequested, Action onExitRequested)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        if (createdNew) return new SingleInstance(mutex, showEvent, exitEvent, onShowRequested, onExitRequested);

        showEvent.Set();
        showEvent.Dispose();
        exitEvent.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>
    /// Asks the running instance to quit and waits until it has (true), or until <paramref name="timeout"/> passes
    /// (false). Returns true at once when nothing runs.
    /// </summary>
    public static bool RequestExit(TimeSpan timeout)
    {
        if (!Mutex.TryOpenExisting(MutexName, out var mutex)) return true;
        using (mutex)
        {
            using (var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName)) exitEvent.Set();
            try
            {
                if (!mutex.WaitOne(timeout)) return false;
            }
            catch (AbandonedMutexException)
            {
                // The instance ended without releasing it (crash): it is gone all the same.
            }
            mutex.ReleaseMutex();
            return true;
        }
    }

    public void Dispose()
    {
        _showRegistration.Unregister(null);
        _exitRegistration.Unregister(null);
        _showEvent.Dispose();
        _exitEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
