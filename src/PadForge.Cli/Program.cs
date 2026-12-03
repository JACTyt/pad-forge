using System.Globalization;
using System.Text;
using PadForge.Core;
using PadForge.Core.Mapping;
using PadForge.Core.Profiles;
using PadForge.Engine;
using PadForge.Engine.Input;
using PadForge.Engine.Output;
using PadForge.Engine.Runtime;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var engine = EngineFactory.CreateDefault(AppPaths.Current);
var inputs = engine.Inputs;

try
{
    return args.FirstOrDefault()?.ToLowerInvariant() switch
    {
        "list" => List(),
        "monitor" when args.Length >= 2 => Monitor(args[1]),
        "run" when args.Length >= 2 => Run(args[1], args[2..]),
        "profiles" => Profiles(),
        "restore-hidden" => RestoreHidden(),
        "devtree" when args.Length >= 2 => DevTree(args[1]),
        "probe" when args.Length >= 2 => Probe(args[1..]),
        "rumble" when args.Length >= 4 => Rumble(args[1], args[2], args[3]),
        "ffbdiag" when args.Length >= 2 && ResolveDevice(args[1]) is var ffbId && ffbId.StartsWith("dinput:")
            => PadForge.Cli.Probe.FfbDiag(Guid.Parse(ffbId.AsSpan(7))),
        _ => Usage(),
    };
}
catch (Exception ex) when (ex is InvalidOperationException or ProfileValidationException
                               or System.Text.Json.JsonException or IOException or ArgumentException)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return 1;
}
finally
{
    engine.Dispose();
}

int Usage()
{
    Console.WriteLine("""
        PadForge CLI prototype

          padforge-cli list                               input devices and output backends
          padforge-cli monitor <device>                   live view of the physical device
          padforge-cli run <device> [options]             emulate a virtual controller
              --target xbox360|ds4                        (default: xbox360, or the profile's target)
              --profile <file.json>                       mapping profile
              --hz <60..1000>                             polling rate (default 1000)
              --hide                                      hide the physical device from games (HidHide)
          padforge-cli probe <device> [seconds] [--analog] log raw input events line by line (DInput: raw indices)
          padforge-cli rumble <device> <low> <high>       test motors (0..1): left, right, then both
          padforge-cli profiles                           list profiles in the data folder
          padforge-cli restore-hidden                     unhide every device PadForge has hidden

        <device> is the number from `list` or an id such as xinput:0.
        """);
    return 2;
}

int List()
{
    Console.WriteLine("Output backends:");
    foreach (var b in engine.Backends)
        Console.WriteLine($"  {b.Name,-10} {b.UnavailableReason ?? "available"}");
    Console.WriteLine();
    Console.WriteLine($"Device hiding (HidHide): {(engine.Hider?.IsAvailable == true ? "available" : "not installed")}");

    Console.WriteLine();
    Console.WriteLine("Input devices:");
    var devices = inputs.Enumerate();
    if (devices.Count == 0) Console.WriteLine("  (none)");
    for (var i = 0; i < devices.Count; i++)
    {
        var d = devices[i];
        Console.WriteLine($"  [{i + 1}] {d.Api,-7} {d.VidPid}  {d.Name}");
        Console.WriteLine($"       {d.Id}{(d.InstanceId is { } iid ? $"   ({iid})" : "")}");
    }
    return 0;
}

string ResolveDevice(string arg)
{
    if (int.TryParse(arg, out var n))
    {
        var devices = inputs.Enumerate();
        if (n < 1 || n > devices.Count) throw new ArgumentException($"No device #{n}; run `list`.");
        return devices[n - 1].Id;
    }
    return arg;
}

int Monitor(string deviceArg)
{
    var id = ResolveDevice(deviceArg);
    using var device = inputs.Open(id) ?? throw new InvalidOperationException($"Device '{id}' is not connected.");
    using var stop = HookCtrlC();
    Console.Clear();
    Console.CursorVisible = false;
    var state = new PadState();
    while (!stop.IsCancellationRequested)
    {
        if (!device.TryRead(ref state))
        {
            Console.WriteLine("Device disconnected.");
            return 1;
        }
        Console.SetCursorPosition(0, 0);
        Console.WriteLine($"{device.Info.Name} ({device.Info.Id})  — Ctrl+C to exit");
        Console.WriteLine();
        Console.Write(Render("raw", state));
        Thread.Sleep(33);
    }
    Console.CursorVisible = true;
    return 0;
}

int Run(string deviceArg, string[] options)
{
    var id = ResolveDevice(deviceArg);
    var profile = new Profile { Name = "CLI" };
    VirtualPadKind? targetOverride = null;
    var hide = false;

    for (var i = 0; i < options.Length; i++)
    {
        var option = options[i];
        string Value() => i + 1 < options.Length ? options[++i] : throw new ArgumentException($"{option} needs a value.");
        switch (option)
        {
            case "--profile":
                profile = ProfileSerializer.Deserialize(File.ReadAllText(Value()));
                break;
            case "--target":
                var target = Value();
                targetOverride = target.ToLowerInvariant() switch
                {
                    "xbox360" or "x360" => VirtualPadKind.Xbox360,
                    "ds4" or "dualshock4" => VirtualPadKind.DualShock4,
                    _ => throw new ArgumentException($"Unsupported target '{target}'. Use xbox360 or ds4."),
                };
                break;
            case "--hz":
                engine.PollingRateHz = int.Parse(Value(), CultureInfo.InvariantCulture);
                break;
            case "--hide":
                hide = true;
                break;
            default:
                throw new ArgumentException($"Unknown option '{option}'.");
        }
    }
    if (targetOverride is { } t) profile.Target = t;
    if (hide) profile.HideSource = true;

    var session = engine.StartSession(id, CompiledProfile.Compile(profile));
    engine.Start();

    using var stop = HookCtrlC();
    Console.Clear();
    Console.CursorVisible = false;
    while (!stop.IsCancellationRequested)
    {
        var s = session.GetStats();
        var sb = new StringBuilder();
        sb.AppendLine($"{session.Device?.Name ?? id} → virtual {session.VirtualPad.Kind}" +
                      (session.VirtualPad.XInputSlot is { } slot ? $" (XInput #{slot + 1})" : "") +
                      $"   profile: {profile.Name}   — Ctrl+C to stop");
        sb.AppendLine($"status: {s.Status,-16} loop: {engine.MeasuredHz,7:F1} Hz   frames: {s.Frames,-10} submits: {s.Submits,-10}");
        sb.AppendLine($"mapping latency: last {s.LastLatencyMs:F3} ms, max {s.MaxLatencyMs:F3} ms");
        sb.AppendLine(session.HiddenInstanceId is { } hidden ? $"hidden from games: {hidden}"
            : session.HideWarning is { } warn ? $"not hidden: {warn}" : "physical device visible to games");
        var fb = s.LastFeedback;
        sb.AppendLine($"feedback → device: low {fb.LowFreq:F2} high {fb.HighFreq:F2} lightbar {fb.Lightbar?.ToString() ?? "-"}      ");
        sb.AppendLine();
        sb.Append(Render("physical", s.Raw));
        sb.AppendLine();
        sb.Append(Render("virtual", s.Mapped));
        Console.SetCursorPosition(0, 0);
        Console.Write(sb.ToString());
        Thread.Sleep(50);
    }
    Console.CursorVisible = true;
    engine.Stop();
    engine.StopSession(session);
    return 0;
}

int Probe(string[] a)
{
    PadForge.Cli.Probe.Analog = a.Contains("--analog");
    var rest = a.Where(x => x != "--analog").ToArray();
    var seconds = rest.Length >= 2 ? int.Parse(rest[1], CultureInfo.InvariantCulture) : 60;
    return PadForge.Cli.Probe.Run(inputs, ResolveDevice(rest[0]), TimeSpan.FromSeconds(seconds), HookCtrlC().Token);
}

int Rumble(string deviceArg, string low, string high)
{
    var id = ResolveDevice(deviceArg);
    using var device = inputs.Open(id) ?? throw new InvalidOperationException($"Device '{id}' is not connected.");
    Console.WriteLine($"{device.Info.Name}: feedback {device.Info.Feedback}");
    float L = float.Parse(low, CultureInfo.InvariantCulture), H = float.Parse(high, CultureInfo.InvariantCulture);
    foreach (var (l, h, label) in new[] { (L, 0f, "low (left)"), (0f, H, "high (right)"), (L, H, "both") })
    {
        Console.WriteLine($"  {label}: {l:F2} / {h:F2} for 1.5 s");
        device.SetFeedback(new PadForge.Core.Feedback.FeedbackCommand(l, h));
        Thread.Sleep(1500);
        device.SetFeedback(PadForge.Core.Feedback.FeedbackCommand.Off);
        Thread.Sleep(700);
    }
    return 0;
}

int DevTree(string instanceId)
{
    foreach (var line in PadForge.Engine.Input.VirtualDeviceFilter.Describe(instanceId)) Console.WriteLine(line);
    Console.WriteLine($"virtual: {PadForge.Engine.Input.VirtualDeviceFilter.IsVirtual(instanceId)}");
    Console.WriteLine("hide set:");
    foreach (var id in PadForge.Engine.Hiding.PnpTree.HideSet(instanceId)) Console.WriteLine($"  {id}");
    return 0;
}

int RestoreHidden()
{
    if (engine.RestoreHiddenDevices(out var error))
    {
        Console.WriteLine("All devices hidden by PadForge are visible again.");
        return 0;
    }
    Console.Error.WriteLine($"error: {error}");
    return 1;
}

int Profiles()
{
    var paths = AppPaths.Current;
    Console.WriteLine($"Data folder: {paths.DataDirectory}{(paths.IsPortable ? " (portable)" : "")}");
    var results = new ProfileStore(paths.ProfilesDirectory).LoadAll();
    if (results.Count == 0) Console.WriteLine("  (no profiles)");
    foreach (var r in results)
    {
        Console.WriteLine(r.Profile is { } p
            ? $"  {Path.GetFileName(r.Path),-40} {p.Name} → {p.Target}"
            : $"  {Path.GetFileName(r.Path),-40} INVALID: {r.Error}");
    }
    return 0;
}

static string Render(string title, in PadState s)
{
    var sb = new StringBuilder();
    sb.AppendLine($"[{title}]");
    sb.AppendLine($"  L ({s.Get(PadAxis.LeftX),6:F3}, {s.Get(PadAxis.LeftY),6:F3})  R ({s.Get(PadAxis.RightX),6:F3}, {s.Get(PadAxis.RightY),6:F3})  " +
                  $"LT {s.LeftTrigger:F2}  RT {s.RightTrigger:F2}");
    sb.AppendLine($"  aux ({s.Get(PadAxis.Aux0),6:F3}, {s.Get(PadAxis.Aux1),6:F3}, {s.Get(PadAxis.Aux2),6:F3}, {s.Get(PadAxis.Aux3),6:F3})");
    var copy = s;
    var pressed = Enumerable.Range(0, PadState.ButtonCount)
        .Where(i => copy.IsPressed(i))
        .Select(i => Enum.IsDefined((PadButton)i) ? ((PadButton)i).ToString() : "button" + i);
    sb.AppendLine($"  buttons: {string.Join(' ', pressed)}".PadRight(Console.WindowWidth - 1));
    return sb.ToString();
}

static CancellationTokenSource HookCtrlC()
{
    var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };
    return cts;
}
