using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Mapping;
using PadForge.Core.Profiles;
using PadForge.Engine.Runtime;

namespace PadForge.Engine.Tests;

public class EmulationSessionTests
{
    private static CompiledProfile Profile(Action<Profile>? configure = null)
    {
        var p = new Profile();
        configure?.Invoke(p);
        return CompiledProfile.Compile(p);
    }

    [Fact]
    public void Tick_MapsAndSubmitsOnlyOnChange()
    {
        var input = new FakeInput(FeedbackCapabilities.Gamepad);
        var pad = new FakeVirtualPad();
        using var session = new EmulationSession("fake:0", () => input, pad,
            Profile(p => p.Map.Add(new MapRule { From = "a", To = "b" })));

        input.Next.Set(PadButton.South, true);
        session.Tick(TimeSpan.FromMilliseconds(1));
        session.Tick(TimeSpan.FromMilliseconds(2));

        Assert.Single(pad.Submitted);
        Assert.True(pad.Submitted[0].IsPressed(PadButton.East));
        Assert.Equal(2, session.GetStats().Frames);
    }

    [Fact]
    public void Disconnect_ReleasesVirtualPad_AndReopensLater()
    {
        var input = new FakeInput(FeedbackCapabilities.Gamepad);
        var opens = 0;
        var pad = new FakeVirtualPad();
        using var session = new EmulationSession("fake:0", () =>
        {
            opens++;
            return input.Connected ? input : null;
        }, pad, Profile());

        input.Next.Set(PadButton.South, true);
        session.Tick(TimeSpan.FromSeconds(1));
        input.Connected = false;
        session.Tick(TimeSpan.FromSeconds(2));

        Assert.True(input.Disposed);
        Assert.Equal(0u, pad.Submitted[^1].Buttons);
        Assert.Equal(SessionStatus.WaitingForDevice, session.GetStats().Status);

        session.Tick(TimeSpan.FromSeconds(2.5)); // reopen attempt fails
        session.Tick(TimeSpan.FromSeconds(3)); // throttled: no attempt within 1 s
        Assert.Equal(2, opens);

        input.Connected = true;
        input.Disposed = false;
        session.Tick(TimeSpan.FromSeconds(4));
        Assert.Equal(SessionStatus.Running, session.GetStats().Status);
        Assert.True(pad.Submitted[^1].IsPressed(PadButton.South));
        Assert.Equal(3, opens);
    }

    [Fact]
    public void Feedback_IsTranslatedForDevice()
    {
        var input = new FakeInput(FeedbackCapabilities.Gamepad);
        var pad = new FakeVirtualPad();
        using var session = new EmulationSession("fake:0", () => input, pad,
            Profile(p => p.Feedback.RumbleScale = 0.5f));

        pad.RaiseFeedback(new FeedbackCommand(1f, 0.5f));

        Assert.Equal(new FeedbackCommand(0.5f, 0.25f), input.Feedback.Single());
    }

    [Fact]
    public void SetProfile_RejectsTargetChange()
    {
        var input = new FakeInput(FeedbackCapabilities.Gamepad);
        using var session = new EmulationSession("fake:0", () => input, new FakeVirtualPad(), Profile());

        Assert.Throws<InvalidOperationException>(() =>
            session.SetProfile(Profile(p => p.Target = VirtualPadKind.DualShock4)));
    }

    [Fact]
    public void Dispose_ReleasesInputAndVirtualPad()
    {
        var input = new FakeInput(FeedbackCapabilities.Gamepad);
        var pad = new FakeVirtualPad();
        var session = new EmulationSession("fake:0", () => input, pad, Profile());

        session.Dispose();

        Assert.True(input.Disposed);
        Assert.True(pad.Disposed);
    }
}
