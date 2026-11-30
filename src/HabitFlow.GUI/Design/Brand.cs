using System.Drawing.Drawing2D;

namespace HabitFlow.GUI.Design;

internal static class Brand
{
    private static Icon Load(int size)
    {
        using var stream = typeof(Brand).Assembly.GetManifestResourceStream("HabitFlow.ico")!;
        using var icon = new Icon(stream, size, size);
        return (Icon)icon.Clone();
    }

    internal static Icon Icon { get; } = Load(32);
    private static readonly Bitmap Mark = LoadMark();

    private static Bitmap LoadMark()
    {
        using var icon = Load(128);
        return icon.ToBitmap();
    }

    internal static void Draw(Graphics graphics, Rectangle bounds)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(Mark, bounds);
        graphics.Restore(state);
    }
}
