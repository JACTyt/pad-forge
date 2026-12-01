using System.ComponentModel;
using PadForge.Core;
using PadForge.Engine.Hiding;
using PadForge.Engine.Input;
using PadForge.Engine.Output;

namespace PadForge.Engine.Runtime;

public static class EngineFactory
{
    public static string HidHideJournalPath(AppPaths paths) => Path.Combine(paths.DataDirectory, "hidhide-journal.json");

    /// <summary>XInput + DirectInput inputs, ViGEmBus output, HidHide hiding (whitelisting the current executable).</summary>
    public static EmulationEngine CreateDefault(AppPaths paths, int pollingRateHz = 1000)
    {
        EmulationEngine? engineRef = null;
        var inputs = new InputRegistry([
            new XInputProvider(() => engineRef?.VirtualXInputSlots ?? new HashSet<int>()),
            new DirectInputProvider(),
            new KeyboardMouseProvider(Path.Combine(paths.DataDirectory, Core.KeyboardMouse.KeyboardMouseLayout.FileName)),
        ]);

        DeviceHider? hider = null;
        if (Environment.ProcessPath is { } exe)
        {
            try
            {
                hider = new DeviceHider(new HidHideStore(), HidHideJournalPath(paths), HidHideClient.ToNtImagePath(exe));
            }
            catch (Win32Exception)
            {
                // Could not resolve the NT path of our executable: hiding stays disabled.
            }
        }

        var engine = new EmulationEngine(inputs, [new ViGEmBackend(), new ViiperBackend()], pollingRateHz, hider);
        engineRef = engine;
        return engine;
    }
}
