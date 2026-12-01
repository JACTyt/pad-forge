using System.Diagnostics;
using PadForge.Core;
using PadForge.Engine.Hiding;
using PadForge.Engine.Hosting;
using PadForge.Engine.Runtime;
using PadForge.Ipc;

namespace PadForge.Agent;

/// <summary>
/// Background emulation agent: runs the engine in the user's session (XInput/DirectInput and the foreground window
/// are only available there) and serves the UI over a per-user named pipe. Survives UI crashes.
/// </summary>
internal static class Program
{
    private const long MaxLogBytes = 1024 * 1024;

    private const string MutexName = @"Local\PadForge.Agent";

    public static async Task<int> Main(string[] args)
    {
        if (args.Contains("--shutdown")) return ShutdownRunningAgent();

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew) return 0;

        var paths = AppPaths.Current;
        using var log = OpenLog(paths);
        Trace.TraceInformation($"PadForge agent {typeof(Program).Assembly.GetName().Version} started, data: {paths.DataDirectory}");

        using var cts = new CancellationTokenSource();
        using var service = EmulationService.CreateDefault(paths, "agent");
        service.ShutdownRequested += () => cts.CancelAfter(TimeSpan.FromMilliseconds(300)); // let the reply flush
        EventHandler onExit = (_, _) => cts.Cancel(); // logoff / taskkill: stop gracefully
        AppDomain.CurrentDomain.ProcessExit += onExit;

        try
        {
            await new PipeServer(service, IpcProtocol.PipeNameForCurrentUser()).RunAsync(cts.Token);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceError($"PadForge agent crashed: {ex}");
            return 1;
        }
        finally
        {
            AppDomain.CurrentDomain.ProcessExit -= onExit; // cts is disposed after this point
            Trace.TraceInformation("PadForge agent stopping.");
        }
        return 0;
    }

    /// <summary>
    /// Used by the uninstaller/updater: stops the running agent gracefully (it unhides devices on exit),
    /// then reverts any HidHide changes left in the journal (e.g. after a crash).
    /// </summary>
    private static int ShutdownRunningAgent()
    {
        using (var client = PipeClient.TryConnect(IpcProtocol.PipeNameForCurrentUser(), TimeSpan.FromSeconds(1)))
            client?.Shutdown();

        var stopped = WaitForAgentExit(TimeSpan.FromSeconds(15));

        var paths = AppPaths.Current;
        var hider = new DeviceHider(new HidHideStore(), EngineFactory.HidHideJournalPath(paths), "");
        try
        {
            if (hider.IsAvailable) hider.RestoreAll();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return 2;
        }
        return stopped ? 0 : 1;
    }

    private static bool WaitForAgentExit(TimeSpan timeout)
    {
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < timeout)
        {
            using var probe = new Mutex(initiallyOwned: false, MutexName, out var createdNew);
            if (createdNew) return true;
            try
            {
                if (probe.WaitOne(TimeSpan.FromMilliseconds(250)))
                {
                    probe.ReleaseMutex();
                    return true;
                }
            }
            catch (AbandonedMutexException)
            {
                return true;
            }
        }
        return false;
    }

    private static TextWriterTraceListener? OpenLog(AppPaths paths)
    {
        try
        {
            Directory.CreateDirectory(paths.LogsDirectory);
            var file = Path.Combine(paths.LogsDirectory, "agent.log");
            if (File.Exists(file) && new FileInfo(file).Length > MaxLogBytes) File.Delete(file);
            var listener = new TextWriterTraceListener(new StreamWriter(file, append: true) { AutoFlush = true })
            {
                TraceOutputOptions = TraceOptions.DateTime,
            };
            Trace.Listeners.Add(listener);
            return listener;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
