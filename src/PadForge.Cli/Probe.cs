using PadForge.Core;
using PadForge.Engine;
using Vortice.DirectInput;

namespace PadForge.Cli;

/// <summary>
/// Line-based log of what a device actually sends, for building per-device profiles: raw DirectInput button
/// indices / POV / axes, or mapped XInput state. Works with redirected output (no cursor tricks).
/// </summary>
internal static class Probe
{
    private const float AxisThreshold = 0.5f;

    /// <summary>Also log every axis step (raw DInput delta ≥ <see cref="AnalogStep"/>), to tell analog from digital.</summary>
    public static bool Analog { get; set; }
    private const int AnalogStep = 1500;

    public static int Run(PadForge.Engine.Runtime.InputRegistry inputs, string id, TimeSpan duration, CancellationToken stop)
    {
        Console.WriteLine($"probe {id} for {duration.TotalSeconds:F0}s");
        return id.StartsWith("dinput:", StringComparison.Ordinal) && Guid.TryParse(id.AsSpan(7), out var guid)
            ? RawDirectInput(guid, duration, stop)
            : Mapped(inputs, id, duration, stop);
    }

    private static int RawDirectInput(Guid guid, TimeSpan duration, CancellationToken stop)
    {
        using var di = DInput.DirectInput8Create();
        using var device = di.CreateDevice(guid);
        device.SetDataFormat<RawJoystickState>().CheckError();
        device.SetCooperativeLevel(IntPtr.Zero, CooperativeLevel.Background | CooperativeLevel.NonExclusive);
        device.Acquire().CheckError();

        Console.WriteLine($"name: {device.DeviceInfo.InstanceName.TrimEnd('\0')}  product: {device.DeviceInfo.ProductGuid}");
        Console.WriteLine($"capabilities: {device.Capabilities.Flags}  " +
                          $"ffb actuators: {device.GetObjects(DeviceObjectTypeFlags.ForceFeedbackActuator).Count}");
        foreach (var e in device.GetEffects())
            Console.WriteLine($"  effect: {e.Name.TrimEnd('\0'),-24} {e.Guid} type {e.Type}");
        foreach (var o in device.GetObjects(DeviceObjectTypeFlags.Axis))
            Console.WriteLine($"  axis object: {o.Name.TrimEnd('\0'),-16} flags {o.ObjectId.Flags} aspect {o.Aspect}");
        foreach (var o in device.GetObjects(DeviceObjectTypeFlags.All))
            Console.WriteLine($"  object: {o.Name.TrimEnd('\0'),-24} type {o.ObjectType} offset {o.Offset}");

        var js = new JoystickState();
        device.Poll();
        device.GetCurrentJoystickState(ref js);
        var rest = Axes(js);
        Console.WriteLine("rest axes: " + string.Join(' ', rest.Select((v, i) => $"{AxisNames[i]}={v}")));

        var prevButtons = js.Buttons.ToArray();
        var prevPov = js.PointOfViewControllers[0];
        var prevAxisState = new int[rest.Length];
        var lastLogged = rest.ToArray();
        var until = DateTime.UtcNow + duration;
        while (!stop.IsCancellationRequested && DateTime.UtcNow < until)
        {
            Thread.Sleep(5);
            try
            {
                device.Poll();
                device.GetCurrentJoystickState(ref js);
            }
            catch (SharpGen.Runtime.SharpGenException)
            {
                device.Acquire();
                continue;
            }
            var stamp = DateTime.Now.ToString("HH:mm:ss.fff");
            for (var i = 0; i < js.Buttons.Length; i++)
            {
                if (js.Buttons[i] == prevButtons[i]) continue;
                Console.WriteLine($"{stamp} button{i} {(js.Buttons[i] ? "DOWN" : "up")}");
                prevButtons[i] = js.Buttons[i];
            }
            var pov = js.PointOfViewControllers[0];
            if (pov != prevPov)
            {
                Console.WriteLine($"{stamp} pov {pov}");
                prevPov = pov;
            }
            var axes = Axes(js);
            for (var i = 0; i < axes.Length; i++)
            {
                if (Analog && Math.Abs(axes[i] - lastLogged[i]) >= AnalogStep)
                {
                    Console.WriteLine($"{stamp} value {AxisNames[i]} {axes[i]}");
                    lastLogged[i] = axes[i];
                }
                // -1 / 0 / +1: which side of rest the axis is pushed past half range.
                var delta = (axes[i] - rest[i]) / 32767.5f;
                var side = delta > AxisThreshold ? 1 : delta < -AxisThreshold ? -1 : 0;
                if (side == prevAxisState[i]) continue;
                Console.WriteLine($"{stamp} axis {AxisNames[i]} {(side switch { 1 => "+", -1 => "-", _ => "rest" })} ({axes[i]})");
                prevAxisState[i] = side;
            }
        }
        device.Unacquire();
        Console.WriteLine("probe done");
        return 0;
    }

    /// <summary>Runs the DirectInput force feedback setup step by step and reports each result; pulses X then Y.</summary>
    public static int FfbDiag(Guid guid)
    {
        void Step(string name, Func<object?> action)
        {
            try
            {
                Console.WriteLine($"{name}: {action() ?? "ok"}");
            }
            catch (SharpGen.Runtime.SharpGenException ex)
            {
                Console.WriteLine($"{name}: FAILED {ex.ResultCode} {ex.Message}");
            }
        }

        using var di = DInput.DirectInput8Create();
        using var device = di.CreateDevice(guid);
        var hwnd = CreateWindowExW(0, "STATIC", "ffbdiag", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Console.WriteLine($"hwnd: 0x{hwnd:X} (error {System.Runtime.InteropServices.Marshal.GetLastPInvokeError()})");
        Step("SetDataFormat", () => device.SetDataFormat<RawJoystickState>());
        Step("SetCooperativeLevel exclusive|background",
            () => device.SetCooperativeLevel(hwnd, CooperativeLevel.Background | CooperativeLevel.Exclusive));
        Step("Acquire", () => device.Acquire());
        Step("Capabilities", () => device.Capabilities.Flags);
        var actuators = device.GetObjects(DeviceObjectTypeFlags.Axis).Where(o => (o.ObjectId.Flags & DeviceObjectTypeFlags.ForceFeedbackActuator) != 0).ToList();
        Console.WriteLine($"actuators: {string.Join(", ", actuators.Select(a => $"{a.Name.TrimEnd('\0')}@{a.Offset}"))}");
        Step("Reset", () => { device.SendForceFeedbackCommand(ForceFeedbackCommand.Reset); return null; });
        Step("SetActuatorsOn", () => { device.SendForceFeedbackCommand(ForceFeedbackCommand.SetActuatorsOn); return null; });

        Step("FF gain property", () => device.Properties.ForceFeedbackGain);
        Step("Autocenter property", () => device.Properties.AutoCenter);

        var x = actuators.FirstOrDefault(o => o.ObjectType == ObjectGuid.XAxis);
        var y = actuators.FirstOrDefault(o => o.ObjectType == ObjectGuid.YAxis);
        if (x is null || y is null)
        {
            Console.WriteLine("need X and Y actuators");
            return 1;
        }
        int X = (int)x.ObjectId, Y = (int)y.ObjectId;
        TypeSpecificParameters Constant() => new ConstantForce { Magnitude = 10_000 };
        TypeSpecificParameters Periodic() => new PeriodicForce { Magnitude = 10_000, Offset = 0, Phase = 0, Period = 50_000 };

        var tests = new (string Name, Guid Effect, int[] Axes, int[] Dirs, Func<TypeSpecificParameters> Params)[]
        {
            ("1 constant X dir+1", EffectGuid.ConstantForce, [X], [1], Constant),
            ("2 constant Y dir+1", EffectGuid.ConstantForce, [Y], [1], Constant),
            ("3 constant X+Y dir(1,1)", EffectGuid.ConstantForce, [X, Y], [1, 1], Constant),
            ("4 sine X dir+1", EffectGuid.Sine, [X], [1], Periodic),
            ("5 sine X+Y dir(1,1)", EffectGuid.Sine, [X, Y], [1, 1], Periodic),
            ("6 square X+Y dir(1,0)", EffectGuid.Square, [X, Y], [1, 0], Periodic),
        };

        Console.WriteLine("starting in 3 s: 6 tests x 3 s, 2 s pause between");
        Thread.Sleep(3000);
        foreach (var t in tests)
        {
            IDirectInputEffect? effect = null;
            Step($"{DateTime.Now:HH:mm:ss} test {t.Name}: create", () =>
            {
                var p = new EffectParameters
                {
                    Flags = EffectFlags.Cartesian | EffectFlags.ObjectIds,
                    Duration = 3_000_000, // µs
                    Gain = 10_000,
                    TriggerButton = -1,
                    Parameters = t.Params(),
                };
                p.SetAxes(t.Axes, t.Dirs);
                effect = device.CreateEffect(t.Effect, p);
                return null;
            });
            if (effect is not null)
            {
                Step("  start", () => effect.Start(1));
                Thread.Sleep(300);
                Step("  status", () => effect.Status);
                Thread.Sleep(2700);
                Step("  stop", () => effect.Stop());
                effect.Dispose();
            }
            Thread.Sleep(2000);
        }
        device.Unacquire();
        return 0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    private static readonly string[] AxisNames = ["X", "Y", "Z", "Rx", "Ry", "Rz", "Slider0", "Slider1"];

    private static int[] Axes(JoystickState js) =>
        [js.X, js.Y, js.Z, js.RotationX, js.RotationY, js.RotationZ, js.Sliders[0], js.Sliders[1]];

    private static int Mapped(PadForge.Engine.Runtime.InputRegistry inputs, string id, TimeSpan duration, CancellationToken stop)
    {
        using var device = inputs.Open(id) ?? throw new InvalidOperationException($"Device '{id}' is not connected.");
        Console.WriteLine($"name: {device.Info.Name}");
        var state = new PadState();
        var prev = new PadState();
        var until = DateTime.UtcNow + duration;
        while (!stop.IsCancellationRequested && DateTime.UtcNow < until)
        {
            Thread.Sleep(5);
            if (!device.TryRead(ref state)) continue;
            var stamp = DateTime.Now.ToString("HH:mm:ss.fff");
            for (var i = 0; i < PadState.ButtonCount; i++)
            {
                if (state.IsPressed(i) == prev.IsPressed(i)) continue;
                var name = Enum.IsDefined((PadButton)i) ? ((PadButton)i).ToString() : "button" + i;
                Console.WriteLine($"{stamp} {name} {(state.IsPressed(i) ? "DOWN" : "up")}");
            }
            foreach (var a in Enum.GetValues<PadAxis>())
            {
                var now = Side(state.Get(a));
                if (now != Side(prev.Get(a))) Console.WriteLine($"{stamp} axis {a} {now switch { 1 => "+", -1 => "-", _ => "rest" }}");
            }
            if (state.LeftTrigger > AxisThreshold != prev.LeftTrigger > AxisThreshold)
                Console.WriteLine($"{stamp} LT {(state.LeftTrigger > AxisThreshold ? "DOWN" : "up")}");
            if (state.RightTrigger > AxisThreshold != prev.RightTrigger > AxisThreshold)
                Console.WriteLine($"{stamp} RT {(state.RightTrigger > AxisThreshold ? "DOWN" : "up")}");
            prev = state;
        }
        Console.WriteLine("probe done");
        return 0;
    }

    private static int Side(float v) => v > AxisThreshold ? 1 : v < -AxisThreshold ? -1 : 0;
}
