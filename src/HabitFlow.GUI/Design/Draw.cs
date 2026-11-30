using System.Drawing.Drawing2D;

namespace HabitFlow.GUI.Design;

/// <summary>Tiện ích vẽ GDI+/GDI dùng chung: hình bo góc, bóng đổ nhẹ, chữ sắc nét, icon, pha màu.</summary>
public static class Draw
{
    public const TextFormatFlags Left = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
    public const TextFormatFlags Center = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine;
    public const TextFormatFlags Right = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine;
    public const TextFormatFlags Wrap = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis;

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    public static void Fill(Graphics g, RectangleF r, float radius, Color color)
    {
        using var path = Rounded(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void Stroke(Graphics g, RectangleF r, float radius, Color color, float width = 1f)
    {
        using var path = Rounded(new RectangleF(r.X + width / 2, r.Y + width / 2, r.Width - width, r.Height - width), radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    /// <summary>Bóng đổ mềm: vài lớp mờ dần, lệch xuống dưới. depth 0 = không bóng.</summary>
    public static void Shadow(Graphics g, RectangleF r, float radius, int depth = 1)
    {
        if (depth <= 0)
            return;
        var layers = depth == 1 ? 4 : 7;
        for (var i = layers; i >= 1; i--)
        {
            var spread = Theme.S(i * (depth == 1 ? 0.8f : 1.2f));
            var rect = new RectangleF(r.X - spread / 2, r.Y + Theme.S(depth) + spread / 3, r.Width + spread, r.Height + spread / 2);
            Fill(g, rect, radius + spread / 2, Color.FromArgb(depth == 1 ? 5 : 7, 24, 32, 72));
        }
    }

    public static void Text(Graphics g, string? text, Font font, Color color, Rectangle r, TextFormatFlags flags = Left) =>
        TextRenderer.DrawText(g, text ?? "", font, r, color, flags);

    public static Size Measure(string? text, Font font, int maxWidth = int.MaxValue, TextFormatFlags flags = Left) =>
        TextRenderer.MeasureText(text ?? "", font, new Size(maxWidth, int.MaxValue), flags);

    /// <summary>Icon Segoe Fluent (hoặc emoji đơn sắc) căn giữa trong khung.</summary>
    public static void Glyph(Graphics g, string glyph, Font font, Color color, Rectangle r) =>
        TextRenderer.DrawText(g, glyph, font, r, color, Center | TextFormatFlags.NoPadding);

    public static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>amount &gt; 0 làm sáng, &lt; 0 làm tối.</summary>
    public static Color Shade(Color c, double amount) => amount >= 0 ? Blend(c, Color.White, amount) : Blend(c, Color.Black, -amount);

    public static Color Tint(Color c, double whiteness = 0.88) => Blend(c, Theme.Surface, whiteness);

    public static Color Alpha(Color c, int alpha) => Color.FromArgb(alpha, c);

    /// <summary>Viên thuốc nhãn (badge); trả về chiều rộng đã vẽ.</summary>
    public static int Pill(Graphics g, string text, Font font, Color fore, Color back, int x, int y, int height, string? glyph = null)
    {
        var pad = Theme.S(9);
        var glyphWidth = glyph is null ? 0 : Theme.S(14);
        var width = Measure(text, font).Width - Theme.S(6) + pad * 2 + glyphWidth;
        var rect = new Rectangle(x, y, width, height);
        Smooth(g);
        Fill(g, rect, height / 2f, back);
        if (glyph != null)
            Glyph(g, glyph, Theme.Icon(7.5f), fore, new Rectangle(x + pad - Theme.S(2), y, glyphWidth, height));
        Text(g, text, font, fore, new Rectangle(x + pad + glyphWidth - Theme.S(3), y, width - pad * 2 - glyphWidth + Theme.S(6), height), Center);
        return width;
    }

    public static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[^2][..1] + parts[^1][..1]).ToUpperInvariant(),
        };
    }

    /// <summary>Tên gọi thân mật kiểu Việt: chữ cuối của họ tên ("Nguyễn Thị An" → "An").</summary>
    public static string GivenName(string fullName) => fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? fullName;

    /// <summary>Màu nền thực sự phía sau một control (bỏ qua các cha trong suốt).</summary>
    public static Color BackOf(Control? control)
    {
        for (var c = control; c != null; c = c.Parent)
            if (c.BackColor.A == 255)
                return c.BackColor;
        return Theme.Bg;
    }

    public static Bitmap Dot(Color color, int size = 10)
    {
        var bmp = new Bitmap(Theme.S(size), Theme.S(size));
        using var g = Graphics.FromImage(bmp);
        Smooth(g);
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 0, 0, bmp.Width - 1, bmp.Height - 1);
        return bmp;
    }
}
