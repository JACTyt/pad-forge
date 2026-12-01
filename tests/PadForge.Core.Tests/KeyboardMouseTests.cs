using PadForge.Core.KeyboardMouse;

namespace PadForge.Core.Tests;

public class KeyboardMouseTests
{
    private static Func<int, bool> Down(params string[] keys)
    {
        var codes = keys.Select(k => InputKeys.TryGetCode(k, out var c) ? c : throw new ArgumentException(k)).ToHashSet();
        return codes.Contains;
    }

    [Fact]
    public void DefaultLayout_Wasd_DrivesLeftStick()
    {
        var mapper = new KeyboardMouseMapper(KeyboardMouseLayout.CreateDefault());

        var s = mapper.Map(Down("W", "D"), 0, 0);
        Assert.Equal(1f, s.Get(PadAxis.LeftY));
        Assert.Equal(1f, s.Get(PadAxis.LeftX));

        var opposite = mapper.Map(Down("A", "D"), 0, 0);
        Assert.Equal(0f, opposite.Get(PadAxis.LeftX));
    }

    [Fact]
    public void Keys_And_MouseButtons_MapToButtonsAndTriggers()
    {
        var mapper = new KeyboardMouseMapper(KeyboardMouseLayout.CreateDefault());
        var s = mapper.Map(Down("Space", "MouseLeft"), 0, 0);

        Assert.True(s.IsPressed(PadButton.South));
        Assert.Equal(1f, s.RightTrigger);
    }

    [Fact]
    public void Mouse_GoesToConfiguredStick()
    {
        var layout = KeyboardMouseLayout.CreateDefault();
        var mapper = new KeyboardMouseMapper(layout);
        Assert.Equal(0.5f, mapper.Map(Down(), 0.5f, -0.25f).Get(PadAxis.RightX));

        layout.Mouse.Stick = MouseStick.None;
        Assert.Equal(0f, new KeyboardMouseMapper(layout).Map(Down(), 0.5f, 0).Get(PadAxis.RightX));
    }

    [Fact]
    public void UnknownKeysAndTargets_AreIgnored()
    {
        var layout = new KeyboardMouseLayout { Bindings = [new("NoSuchKey", "a"), new("W", "nope"), new("E", "b")] };
        var mapper = new KeyboardMouseMapper(layout);
        Assert.Single(mapper.Codes);
    }

    [Fact]
    public void MouseFilter_StillMouse_IsCentered_MovingMouse_BeatsAntiDeadzone()
    {
        var f = new MouseStickFilter(new MouseStickSettings { SmoothingMs = 0, AntiDeadzone = 0.2f });
        Assert.Equal((0f, 0f), f.Update(0, 0, 1));

        var (x, y) = f.Update(1, 0, 1); // slow move
        Assert.True(x >= 0.2f);
        Assert.Equal(0f, y);

        var (fx, _) = f.Update(100, 0, 1); // fast move saturates
        Assert.Equal(1f, fx, 3);
    }

    [Fact]
    public void MouseFilter_DownIsStickDown_UnlessInverted()
    {
        Assert.True(new MouseStickFilter(new MouseStickSettings { SmoothingMs = 0 }).Update(0, 5, 1).Y < 0);
        Assert.True(new MouseStickFilter(new MouseStickSettings { SmoothingMs = 0, InvertY = true }).Update(0, 5, 1).Y > 0);
    }

    [Fact]
    public void MouseFilter_Smoothing_DecaysAfterStop()
    {
        var f = new MouseStickFilter(new MouseStickSettings { SmoothingMs = 10 });
        for (var i = 0; i < 50; i++) f.Update(10, 0, 1);
        var moving = f.Update(10, 0, 1).X;
        float stopped = moving;
        for (var i = 0; i < 200; i++) stopped = f.Update(0, 0, 1).X;

        Assert.True(moving > 0.5f);
        Assert.Equal(0f, stopped);
    }

    [Fact]
    public void KeyNames_RoundTrip()
    {
        foreach (var name in new[] { "W", "Space", "LeftShift", "F8", "MouseX1", "WheelUp", "D5", "NumPad0" })
        {
            Assert.True(InputKeys.TryGetCode(name, out var code));
            Assert.Equal(code, InputKeys.TryGetCode(InputKeys.NameOf(code), out var again) ? again : -1);
        }
    }
}
