using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SteelSeriesEngine.ResourceMonitor.App.Services;

/// <summary>
/// Allows one running copy per Windows session. All copies share one GameSense game and one config.json,
/// so two of them would overwrite each other's OLED frames and settings.
/// Starting the app again shows the running copy; starting it elevated replaces a non-elevated copy.
/// Acquire and dispose on the same thread (a mutex is owned by a thread).
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string DefaultName = @"Local\SteelSeriesEngine.ResourceMonitor";
    private const int AnyProcess = -1;

    private readonly Mutex _instance;
    private readonly Mutex? _elevatedMarker;
    private readonly EventWaitHandle _show;
    private readonly EventWaitHandle _exit;
    private readonly List<RegisteredWaitHandle> _waits = [];

    /// <summary>Raised on a thread-pool thread when another copy was started and this window should appear.</summary>
    public event Action? ShowRequested;

    /// <summary>Raised on a thread-pool thread when an elevated copy wants to take over.</summary>
    public event Action? ExitRequested;

    private SingleInstanceGuard(Mutex instance, Mutex? elevatedMarker, EventWaitHandle show, EventWaitHandle exit)
    {
        (_instance, _elevatedMarker, _show, _exit) = (instance, elevatedMarker, show, exit);
    }

    /// <summary>
    /// Returns the guard if this process may run, or null if it must exit.
    /// <paramref name="timedOut"/> is set when the running copy was asked to exit but did not.
    /// </summary>
    public static SingleInstanceGuard? TryAcquire(
        bool isElevated, bool showExisting, out bool timedOut, string name = DefaultName, TimeSpan? takeoverTimeout = null)
    {
        timedOut = false;
        var instance = CreateMutex(name);
        var show = CreateEvent(name + ".Show");
        var exit = CreateEvent(name + ".Exit");

        bool acquired = Wait(instance, TimeSpan.Zero);
        if (!acquired && isElevated && !IsElevatedCopyRunning(name))
        {
            exit.Set();
            acquired = Wait(instance, takeoverTimeout ?? TimeSpan.FromSeconds(15));
            timedOut = !acquired;
        }
        else if (!acquired && showExisting)
        {
            AllowSetForegroundWindow(AnyProcess);
            show.Set();
        }

        if (!acquired)
        {
            instance.Dispose();
            show.Dispose();
            exit.Dispose();
            return null;
        }

        // Drop signals that were meant for the previous owner.
        show.Reset();
        exit.Reset();
        return new SingleInstanceGuard(instance, isElevated ? CreateMutex(name + ".Elevated") : null, show, exit);
    }

    /// <summary>Starts raising events; call after subscribing.</summary>
    public void Listen()
    {
        _waits.Add(ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => ShowRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false));
        _waits.Add(ThreadPool.RegisterWaitForSingleObject(_exit, (_, _) => ExitRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false));
    }

    public void Dispose()
    {
        foreach (var wait in _waits)
            wait.Unregister(null);
        _waits.Clear();

        _elevatedMarker?.Dispose();
        _show.Dispose();
        _exit.Dispose();
        _instance.ReleaseMutex();
        _instance.Dispose();
    }

    private static bool Wait(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            // The previous copy crashed or was killed; ownership passes to us.
            return true;
        }
    }

    private static bool IsElevatedCopyRunning(string name)
    {
        if (!Mutex.TryOpenExisting(name + ".Elevated", out var marker))
            return false;
        marker.Dispose();
        return true;
    }

    // Default permissions of an elevated process would lock out non-elevated copies of the same user.
    private static readonly SecurityIdentifier InteractiveUser = new(WellKnownSidType.InteractiveSid, null);

    private static Mutex CreateMutex(string name)
    {
        var security = new MutexSecurity();
        security.AddAccessRule(new MutexAccessRule(InteractiveUser, MutexRights.FullControl, AccessControlType.Allow));
        return MutexAcl.Create(initiallyOwned: false, name, out _, security);
    }

    private static EventWaitHandle CreateEvent(string name)
    {
        var security = new EventWaitHandleSecurity();
        security.AddAccessRule(new EventWaitHandleAccessRule(InteractiveUser, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, name, out _, security);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
