using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;

namespace PadForge.Engine.Tests;

internal sealed class FakeInput(FeedbackCapabilities caps) : IInputDevice
{
    public PadState Next;
    public bool Connected = true;
    public readonly List<FeedbackCommand> Feedback = [];
    public bool Disposed;

    public InputDeviceInfo Info { get; } = new("fake:0", "Fake pad", "fake", 0x054C, 0x09CC, caps);

    public bool TryRead(ref PadState state)
    {
        if (!Connected) return false;
        state = Next;
        return true;
    }

    public void SetFeedback(in FeedbackCommand command) => Feedback.Add(command);

    public void Dispose() => Disposed = true;
}

internal sealed class FakeVirtualPad(VirtualPadKind kind = VirtualPadKind.Xbox360, PadModel? model = null) : IVirtualPad
{
    public readonly List<PadState> Submitted = [];
    public bool Disposed;

    public VirtualPadKind Kind { get; } = kind;
    public PadModel? Model { get; } = model;
    public int? XInputSlot => 1;
    public event Action<FeedbackCommand>? Feedback;

    public void Submit(in PadState state) => Submitted.Add(state);

    public void RaiseFeedback(FeedbackCommand cmd) => Feedback?.Invoke(cmd);

    public void Dispose() => Disposed = true;
}
