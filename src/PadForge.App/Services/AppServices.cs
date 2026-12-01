using System.Diagnostics;
using PadForge.Core;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;
using PadForge.Engine.Hosting;
using PadForge.Ipc;

namespace PadForge.App.Services;

/// <summary>Everything view models need: the emulation host (agent or in-process), profiles and UI settings.</summary>
public sealed class AppServices : IDisposable
{
    public const string AgentExeName = "PadForge.Agent.exe";

    private AppServices(AppPaths paths, IEmulationHost host, bool isAgent, string? warning)
    {
        Paths = paths;
        Host = host;
        IsAgent = isAgent;
        StartupWarning = warning;
        Profiles = new ProfileStore(paths.ProfilesDirectory);
        SettingsStore = new SettingsStore(paths);
        Settings = SettingsStore.Load();
    }

    public AppPaths Paths { get; }
    public IEmulationHost Host { get; }
    /// <summary>True when emulation runs in the background agent (survives closing the UI).</summary>
    public bool IsAgent { get; }
    public string? StartupWarning { get; }
    public ProfileStore Profiles { get; }
    public SettingsStore SettingsStore { get; }
    public AppSettings Settings { get; }

    public void SaveSettings() => SettingsStore.Save(Settings);

    /// <summary>
    /// Installed copy with <c>PadForge.Agent.exe</c> next to the UI: connect to (or start) the agent.
    /// Portable copy, or agent unavailable: run the engine in-process.
    /// </summary>
    public static AppServices Create(AppPaths paths)
    {
        var agentExe = Path.Combine(AppContext.BaseDirectory, AgentExeName);
        if (paths.IsPortable || !File.Exists(agentExe))
            return new AppServices(paths, EmulationService.CreateDefault(paths, "in-process"), false, null);

        var pipe = IpcProtocol.PipeNameForCurrentUser();
        var client = PipeClient.TryConnect(pipe, TimeSpan.FromMilliseconds(300));
        if (client is null)
        {
            try
            {
                Process.Start(new ProcessStartInfo(agentExe) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory })?.Dispose();
                var deadline = Stopwatch.StartNew();
                while (client is null && deadline.Elapsed < TimeSpan.FromSeconds(8))
                    client = PipeClient.TryConnect(pipe, TimeSpan.FromMilliseconds(500));
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Trace.TraceWarning($"PadForge: cannot start agent: {ex.Message}");
            }
        }

        return client is not null
            ? new AppServices(paths, client, true, null)
            : new AppServices(paths, EmulationService.CreateDefault(paths, "in-process"), false,
                L.T("Фоновий агент не запустився — емуляція працює всередині вікна і зупиниться при виході."));
    }

    public void Dispose() => Host.Dispose();
}
