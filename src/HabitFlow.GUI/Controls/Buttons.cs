using System.ComponentModel;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

public enum ButtonKind { Primary, Secondary, Ghost, Soft, Danger }

/// <summary>
/// Nút bo góc của Design System. Kế thừa Button nên giữ nguyên hành vi chuẩn (Enter/Space, AcceptButton,
/// DialogResult, trình đọc màn hình); chỉ thay phần vẽ. Busy = vòng xoay khi đang xử lý.
/// </summary>
public class AppButton : Button
{
    private bool _hover, _down, _busy;
    private float _spin;
    private readonly System.Windows.Forms.Timer _spinner = new() { Interval = 30 };

    public AppButton(string text, ButtonKind kind = ButtonKind.Secondary, string? glyph = null, bool compact = false)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = text;
        Kind = kind;
        Glyph = glyph;
        Compact = compact;
        Font = Theme.BodyStrong;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty;
        UseMnemonic = false;
        _spinner.Tick += (_, _) => { _spin = (_spin + 18) % 360; Invalidate(); };
        Disposed += (_, _) => _spinner.Dispose();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonKind Kind { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Glyph { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Compact { get; set; }

    /// <summary>Đang xử lý: hiện vòng xoay, bỏ qua các lần bấm tiếp theo.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Busy
    {
        get => _busy;
        set
        {
            _busy = value;
            if (value) _spinner.Start(); else _spinner.Stop();
            Cursor = value ? Cursors.WaitCursor : Cursors.Hand;
            Invalidate();
        }
    }

    private int BoxHeight => Theme.S(Compact ? 30 : 36);

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = string.IsNullOrEmpty(Text) ? 0 : Draw.Measure(Text, Font).Width - Theme.S(6);
        var glyph = Glyph is null ? 0 : Theme.S(16) + (text > 0 ? Theme.S(8) : 0);
        var pad = text == 0 ? (BoxHeight - Theme.S(16)) / 2 : Theme.S(Compact ? 12 : 16);
        return new Size(text + glyph + pad * 2, BoxHeight);
    }

    protected override void OnClick(EventArgs e)
    {
        if (!_busy)
            base.OnClick(e);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs mevent) { base.OnMouseDown(mevent); _down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs mevent) { base.OnMouseUp(mevent); _down = false; Invalidate(); }

    private (Color Back, Color Fore, Color Border) Colors()
    {
        var (back, fore, border) = Kind switch
        {
            ButtonKind.Primary => (_down ? Draw.Shade(Theme.Primary, -0.18) : _hover ? Theme.PrimaryHover : Theme.Primary, Color.White, Color.Empty),
            ButtonKind.Danger => (_down ? Draw.Shade(Theme.Danger, -0.18) : _hover ? Draw.Shade(Theme.Danger, -0.08) : Theme.Danger, Color.White, Color.Empty),
            ButtonKind.Soft => (_down ? Theme.Accent.SoftStrong : _hover ? Draw.Blend(Theme.Accent.Soft, Theme.Accent.SoftStrong, 0.5) : Theme.PrimarySoft,
                Theme.OnPrimarySoft, Color.Empty),
            ButtonKind.Ghost => (_down ? Theme.Pressed : _hover ? (ForeColor == Theme.Danger ? Theme.DangerSoft : Theme.Hover) : Color.Empty,
                ForeColor == Theme.Danger ? Theme.Danger : Theme.Text2, Color.Empty),
            _ => (_down ? Theme.Pressed : _hover ? Theme.Hover : Theme.Surface, Theme.Text, Theme.Border),
        };
        if (!Enabled)
            (back, fore) = (back == Color.Empty ? back : Draw.Blend(back, Theme.Surface, 0.45), Draw.Blend(fore, Theme.Surface, 0.5));
        return (back, fore, border);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Draw.BackOf(Parent));
        Draw.Smooth(g);
        var box = new RectangleF(0, (Height - BoxHeight) / 2f, Width, BoxHeight);
        var (back, fore, border) = Colors();
        var radius = Theme.S(Theme.RadiusControl);
        if (back != Color.Empty)
            Draw.Fill(g, box, radius, back);
        if (border != Color.Empty)
            Draw.Stroke(g, box, radius, _hover ? Theme.BorderStrong : border);
        if (Focused && ShowFocusCues)
            Draw.Stroke(g, RectangleF.Inflate(box, -1, -1), radius, Draw.Alpha(Theme.Primary, 140), 2);

        var textWidth = string.IsNullOrEmpty(Text) ? 0 : Draw.Measure(Text, Font).Width - Theme.S(6);
        var glyphWidth = Glyph is null && !_busy ? 0 : Theme.S(16);
        var gap = glyphWidth > 0 && textWidth > 0 ? Theme.S(8) : 0;
        var x = TextAlign == ContentAlignment.MiddleLeft ? Theme.S(14) : (Width - textWidth - glyphWidth - gap) / 2;
        var rect = Rectangle.Round(box);
        if (_busy)
        {
            using var pen = new Pen(fore, Theme.S(2f)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            var s = Theme.S(12);
            g.DrawArc(pen, x + (glyphWidth - s) / 2, rect.Top + (rect.Height - s) / 2, s, s, _spin, 270);
        }
        else if (Glyph != null)
            Draw.Glyph(g, Glyph, Theme.Icon(Compact ? 9.75f : 10.5f), fore, new Rectangle(x, rect.Top, glyphWidth, rect.Height));
        if (textWidth > 0)
            Draw.Text(g, Text, Font, fore, new Rectangle(x + glyphWidth + gap - Theme.S(3), rect.Top, textWidth + Theme.S(6), rect.Height), Draw.Center);
    }
}

/// <summary>Nút vuông chỉ có icon (sửa, xóa, đóng…), kèm chú thích khi rê chuột.</summary>
public sealed class IconButton : AppButton
{
    private static readonly ToolTip Tips = new() { InitialDelay = 400 };

    public IconButton(string glyph, string tooltip, ButtonKind kind = ButtonKind.Ghost, bool compact = true) : base("", kind, glyph, compact)
    {
        AccessibleName = tooltip;
        Tips.SetToolTip(this, tooltip);
    }
}

/// <summary>Liên kết dạng chữ màu nhấn ("Xem tất cả →").</summary>
public sealed class LinkText : Label
{
    public LinkText(string text)
    {
        Text = text;
        Font = Theme.BodyStrong;
        ForeColor = Theme.OnPrimarySoft;
        AutoSize = true;
        Cursor = Cursors.Hand;
        UseMnemonic = false;
        BackColor = Color.Transparent;
        MouseEnter += (_, _) => ForeColor = Draw.Shade(Theme.OnPrimarySoft, Theme.IsDark ? 0.12 : -0.12);
        MouseLeave += (_, _) => ForeColor = Theme.OnPrimarySoft;
    }
}

/// <summary>Trình vẽ menu thả xuống: nền trắng bo góc, mục rê chuột tô nhạt, khoảng cách thoáng.</summary>
public sealed class MenuRenderer : ToolStripProfessionalRenderer
{
    public static readonly MenuRenderer Instance = new();

    /// <summary>Đánh dấu mục đang được chọn trong ô chọn (tô nền nhạt cả dòng thay cho dấu check).</summary>
    public const string Current = "current";

    private MenuRenderer() : base(new Palette()) => RoundedEdges = true;

    /// <summary>Hủy menu sau khi sự kiện đóng chạy xong; nếu control chủ đã bị đóng (hộp thoại tắt khi menu đang mở) thì hủy ngay.</summary>
    public static void DisposeLater(Control owner, IDisposable menu)
    {
        if (owner is { IsDisposed: false, IsHandleCreated: true })
            owner.BeginInvoke(menu.Dispose);
        else
            menu.Dispose();
    }

    public static ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip { Renderer = Instance, Font = Theme.Body, ShowImageMargin = false, Padding = new Padding(Theme.S(4)), DropShadowEnabled = true };
        menu.Opening += (_, _) =>
        {
            var rows = menu.Items.OfType<ToolStripMenuItem>().ToList();
            if (rows.Count == 0) return;
            menu.Tag = rows.Any(row => row.Tag is string or DotMark);
            var width = Math.Max(menu.MinimumSize.Width - menu.Padding.Horizontal,
                rows.Max(row => TextLeft(row) + Draw.Measure(row.Text, row.Font).Width + Theme.S(12)));
            foreach (var row in rows)
            {
                row.AutoSize = false;
                row.Size = new Size(width, Theme.S(32));
            }
        };
        return menu;
    }

    public static ToolStripMenuItem Item(ContextMenuStrip menu, string text, Action action, string? glyph = null, bool danger = false)
    {
        var item = new ToolStripMenuItem(text.Replace("&", "&&")) { Padding = Padding.Empty, Tag = glyph };
        if (danger)
            item.ForeColor = Theme.Danger;
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var current = e.Item.AccessibleDescription == Current;
        if (!(e.Item.Selected || current) || !e.Item.Enabled)
            return;
        Draw.Smooth(e.Graphics);
        var color = current ? (e.Item.Selected ? Theme.Accent.SoftStrong : Theme.PrimarySoft) : Theme.Hover;
        Draw.Fill(e.Graphics, new RectangleF(0, 1, e.Item.Width, e.Item.Height - 2), Theme.S(8), color);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

    /// <summary>Mục có chấm màu (ô chọn danh mục); Color = null: chừa chỗ để chữ thẳng hàng.</summary>
    public sealed record DotMark(Color? Color);

    private static int TextLeft(ToolStripItem item) => Theme.S(item.Owner?.Tag is true ? 34 : 10);

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var item = e.Item;
        var g = e.Graphics;
        var icon = new Rectangle(Theme.S(10), 0, Theme.S(16), item.Height);
        if (item.Tag is string glyph)
            Draw.Glyph(g, glyph, Theme.Icon(9.75f), item.ForeColor == Theme.Danger ? Theme.Danger : Theme.Text2, icon);
        else if (item.Tag is DotMark { Color: { } color })
        {
            Draw.Smooth(g);
            var size = Theme.S(10);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, icon.Left + (icon.Width - size) / 2f, (icon.Height - size) / 2f, size, size);
        }
        var left = TextLeft(item);
        var fore = !item.Enabled ? Theme.Muted : item.ForeColor == Theme.Danger ? Theme.Danger : Theme.Text;
        Draw.Text(g, e.Text?.Replace("&&", "&"), e.TextFont ?? Theme.Body, fore,
            new Rectangle(left, 0, item.Width - left - Theme.S(8), item.Height));
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Divider);
        var y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, Theme.S(8), y, e.Item.Width - Theme.S(8), y);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
    }

    private sealed class Palette : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Theme.Hover;
        public override Color SeparatorDark => Theme.Divider;
        public override Color SeparatorLight => Theme.Surface;
    }
}
