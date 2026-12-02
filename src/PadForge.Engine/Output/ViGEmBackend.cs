using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Nefarius.ViGEm.Client.Targets.Xbox360.Exceptions;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;

namespace PadForge.Engine.Output;

/// <summary>
/// ViGEmBus backend: virtual Xbox 360 and DualShock 4 (driver is end-of-life but still works), optionally posing as
/// another model of the same protocol (custom VID:PID). "Xbox Series X|S" is an Xbox 360 pad with the Series VID:PID:
/// games get XInput, Steam/SDL name it by its id; there is no Share button and no impulse triggers.
/// </summary>
public sealed class ViGEmBackend : IOutputBackend
{
    private readonly ViGEmClient? _client;

    public ViGEmBackend()
    {
        try
        {
            _client = new ViGEmClient();
        }
        catch (VigemBusNotFoundException)
        {
            UnavailableReason = "ViGEmBus driver is not installed.";
        }
        catch (VigemBusVersionMismatchException)
        {
            UnavailableReason = "ViGEmBus driver version is not supported.";
        }
        catch (VigemBusAccessFailedException)
        {
            UnavailableReason = "Access to ViGEmBus failed.";
        }
    }

    public string Name => "ViGEmBus";

    public string? UnavailableReason { get; }

    public bool Supports(VirtualPadKind kind) =>
        _client is not null && kind is VirtualPadKind.Xbox360 or VirtualPadKind.DualShock4 or VirtualPadKind.XboxSeries;

    public IVirtualPad Create(VirtualPadKind kind) => Create(kind, null);

    public IVirtualPad Create(VirtualPadKind kind, PadModel? model)
    {
        if (_client is null) throw new InvalidOperationException(UnavailableReason);
        if (model is not null && model.Kind != kind) model = null; // a model only applies to its own protocol
        return kind switch
        {
            VirtualPadKind.Xbox360 => new Xbox360Pad(model is null
                ? _client.CreateXbox360Controller()
                : _client.CreateXbox360Controller(model.Vid, model.Pid), kind, model),
            VirtualPadKind.XboxSeries => new Xbox360Pad(
                _client.CreateXbox360Controller(ControllerModels.XboxSeries.Vid, ControllerModels.XboxSeries.Pid), kind, null),
            VirtualPadKind.DualShock4 => new DualShock4Pad(model is null
                ? _client.CreateDualShock4Controller()
                : _client.CreateDualShock4Controller(model.Vid, model.Pid), model),
            _ => throw new NotSupportedException($"{Name} cannot emulate {kind}."),
        };
    }

    public void Dispose() => _client?.Dispose();

    private static byte ToByte(float unit) => (byte)MathF.Round(Math.Clamp(unit, 0f, 1f) * 255f);

    private sealed class Xbox360Pad : IVirtualPad
    {
        private readonly IXbox360Controller _pad;

        public Xbox360Pad(IXbox360Controller pad, VirtualPadKind kind, PadModel? model)
        {
            _pad = pad;
            Kind = kind;
            Model = model;
            _pad.AutoSubmitReport = false;
            _pad.FeedbackReceived += OnFeedback;
            _pad.Connect();
        }

        private int? _slot;

        public VirtualPadKind Kind { get; }
        public PadModel? Model { get; }

        /// <summary>The driver reports the XInput slot a moment after Connect: query until known.</summary>
        public int? XInputSlot
        {
            get
            {
                if (_slot is null)
                {
                    try
                    {
                        _slot = _pad.UserIndex;
                    }
                    catch (Xbox360UserIndexNotReportedException)
                    {
                        // Not yet; ask again next time.
                    }
                }
                return _slot;
            }
        }
        public event Action<FeedbackCommand>? Feedback;

        public void Submit(in PadState s)
        {
            ushort b = 0;
            if (s.IsPressed(PadButton.DpadUp)) b |= 0x0001;
            if (s.IsPressed(PadButton.DpadDown)) b |= 0x0002;
            if (s.IsPressed(PadButton.DpadLeft)) b |= 0x0004;
            if (s.IsPressed(PadButton.DpadRight)) b |= 0x0008;
            if (s.IsPressed(PadButton.Start)) b |= 0x0010;
            if (s.IsPressed(PadButton.Back)) b |= 0x0020;
            if (s.IsPressed(PadButton.LeftStick)) b |= 0x0040;
            if (s.IsPressed(PadButton.RightStick)) b |= 0x0080;
            if (s.IsPressed(PadButton.LeftShoulder)) b |= 0x0100;
            if (s.IsPressed(PadButton.RightShoulder)) b |= 0x0200;
            if (s.IsPressed(PadButton.Guide)) b |= 0x0400;
            if (s.IsPressed(PadButton.South)) b |= 0x1000;
            if (s.IsPressed(PadButton.East)) b |= 0x2000;
            if (s.IsPressed(PadButton.West)) b |= 0x4000;
            if (s.IsPressed(PadButton.North)) b |= 0x8000;

            _pad.SetButtonsFull(b);
            _pad.LeftThumbX = ToShort(s.Get(PadAxis.LeftX));
            _pad.LeftThumbY = ToShort(s.Get(PadAxis.LeftY));
            _pad.RightThumbX = ToShort(s.Get(PadAxis.RightX));
            _pad.RightThumbY = ToShort(s.Get(PadAxis.RightY));
            _pad.LeftTrigger = ToByte(s.LeftTrigger);
            _pad.RightTrigger = ToByte(s.RightTrigger);
            _pad.SubmitReport();
        }

        private static short ToShort(float v) => (short)MathF.Round(Math.Clamp(v, -1f, 1f) * 32767f);

        private void OnFeedback(object sender, Xbox360FeedbackReceivedEventArgs e) =>
            Feedback?.Invoke(new FeedbackCommand(e.LargeMotor / 255f, e.SmallMotor / 255f, PlayerIndex: e.LedNumber));

        public void Dispose()
        {
            _pad.FeedbackReceived -= OnFeedback;
            try
            {
                _pad.Disconnect();
            }
            catch (VigemTargetNotPluggedInException)
            {
            }
        }
    }

    private sealed class DualShock4Pad : IVirtualPad
    {
        private readonly IDualShock4Controller _pad;
        private readonly Thread _feedbackThread;
        private volatile bool _disposed;

        public DualShock4Pad(IDualShock4Controller pad, PadModel? model)
        {
            _pad = pad;
            Model = model;
            _pad.AutoSubmitReport = false;
            _pad.Connect();
            _feedbackThread = new Thread(FeedbackLoop) { Name = "PadForge DS4 feedback", IsBackground = true };
            _feedbackThread.Start();
        }

        public VirtualPadKind Kind => VirtualPadKind.DualShock4;
        public PadModel? Model { get; }
        public int? XInputSlot => null;
        public event Action<FeedbackCommand>? Feedback;

        public void Submit(in PadState s)
        {
            _pad.SetButtonState(DualShock4Button.Cross, s.IsPressed(PadButton.South));
            _pad.SetButtonState(DualShock4Button.Circle, s.IsPressed(PadButton.East));
            _pad.SetButtonState(DualShock4Button.Square, s.IsPressed(PadButton.West));
            _pad.SetButtonState(DualShock4Button.Triangle, s.IsPressed(PadButton.North));
            _pad.SetButtonState(DualShock4Button.ShoulderLeft, s.IsPressed(PadButton.LeftShoulder));
            _pad.SetButtonState(DualShock4Button.ShoulderRight, s.IsPressed(PadButton.RightShoulder));
            _pad.SetButtonState(DualShock4Button.Share, s.IsPressed(PadButton.Back));
            _pad.SetButtonState(DualShock4Button.Options, s.IsPressed(PadButton.Start));
            _pad.SetButtonState(DualShock4Button.ThumbLeft, s.IsPressed(PadButton.LeftStick));
            _pad.SetButtonState(DualShock4Button.ThumbRight, s.IsPressed(PadButton.RightStick));
            // DS4 reports L2/R2 both as analog and as digital buttons.
            _pad.SetButtonState(DualShock4Button.TriggerLeft, s.LeftTrigger > 0.1f);
            _pad.SetButtonState(DualShock4Button.TriggerRight, s.RightTrigger > 0.1f);

            byte special = 0;
            if (s.IsPressed(PadButton.Guide)) special |= 1;
            if (s.IsPressed(PadButton.Touchpad)) special |= 2;
            _pad.SetSpecialButtonsFull(special);

            _pad.SetDPadDirection(DPad(s));

            _pad.LeftThumbX = AxisToByte(s.Get(PadAxis.LeftX));
            _pad.LeftThumbY = AxisToByte(-s.Get(PadAxis.LeftY)); // DS4: 0 = up
            _pad.RightThumbX = AxisToByte(s.Get(PadAxis.RightX));
            _pad.RightThumbY = AxisToByte(-s.Get(PadAxis.RightY));
            _pad.LeftTrigger = ToByte(s.LeftTrigger);
            _pad.RightTrigger = ToByte(s.RightTrigger);
            _pad.SubmitReport();
        }

        private static byte AxisToByte(float v) => (byte)MathF.Round((Math.Clamp(v, -1f, 1f) + 1f) * 127.5f);

        private static DualShock4DPadDirection DPad(in PadState s)
        {
            var up = s.IsPressed(PadButton.DpadUp);
            var down = s.IsPressed(PadButton.DpadDown);
            var left = s.IsPressed(PadButton.DpadLeft);
            var right = s.IsPressed(PadButton.DpadRight);
            if (up && down) up = down = false;
            if (left && right) left = right = false;

            return (up, down, left, right) switch
            {
                (true, _, true, _) => DualShock4DPadDirection.Northwest,
                (true, _, _, true) => DualShock4DPadDirection.Northeast,
                (_, true, true, _) => DualShock4DPadDirection.Southwest,
                (_, true, _, true) => DualShock4DPadDirection.Southeast,
                (true, _, _, _) => DualShock4DPadDirection.North,
                (_, true, _, _) => DualShock4DPadDirection.South,
                (_, _, true, _) => DualShock4DPadDirection.West,
                (_, _, _, true) => DualShock4DPadDirection.East,
                _ => DualShock4DPadDirection.None,
            };
        }

        private void FeedbackLoop()
        {
            var last = FeedbackCommand.Off;
            while (!_disposed)
            {
                byte[] report;
                try
                {
                    report = _pad.AwaitRawOutputReport(250, out var timedOut).ToArray();
                    if (timedOut) continue;
                }
                catch (Exception ex)
                {
                    if (_disposed) return;
                    System.Diagnostics.Trace.TraceWarning($"PadForge: DS4 output report read failed: {ex.Message}");
                    Thread.Sleep(100);
                    continue;
                }

                if (Ds4OutputReport.TryParse(report, last, out var cmd))
                {
                    last = cmd;
                    Feedback?.Invoke(cmd);
                }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            try
            {
                _pad.Disconnect();
            }
            catch (VigemTargetNotPluggedInException)
            {
            }
            _feedbackThread.Join(TimeSpan.FromSeconds(1));
        }
    }
}
