using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace PadForge.App.Services;

/// <summary>Draws the app/tray icon at runtime: a schematic gamepad on a rounded tile (no logos, no binary assets).</summary>
public static class AppIcon
{
    private static readonly Color Tile = Color.FromRgb(0x25, 0x63, 0xEB);
    private static readonly Color Active = Color.FromRgb(0x16, 0xA3, 0x4A);

    public static WindowIcon Create(bool active = false)
    {
        const int size = 64;
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            ctx.DrawRectangle(new SolidColorBrush(active ? Active : Tile), null, new RoundedRect(new Rect(2, 2, 60, 60), 14));

            var body = Geometry.Parse(
                "M 18,22 L 46,22 C 54,22 58,30 59,38 C 60,46 56,50 52,50 C 48,50 46,44 42,42 " +
                "L 22,42 C 18,44 16,50 12,50 C 8,50 4,46 5,38 C 6,30 10,22 18,22 Z");
            ctx.DrawGeometry(Brushes.White, null, body);

            var ink = new SolidColorBrush(active ? Active : Tile);
            ctx.DrawRectangle(ink, null, new Rect(15, 30, 10, 3));
            ctx.DrawRectangle(ink, null, new Rect(18.5, 26.5, 3, 10));
            ctx.DrawEllipse(ink, null, new Point(44, 29), 2.5, 2.5);
            ctx.DrawEllipse(ink, null, new Point(49, 34), 2.5, 2.5);
        }
        return new WindowIcon(bitmap);
    }
}
