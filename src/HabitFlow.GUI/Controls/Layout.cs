using System.ComponentModel;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>Control tự vẽ: chống nháy, góc bo vẽ bằng màu nền của cha, theo dõi rê chuột / nhấn.</summary>
public abstract class PaintedControl : Control
{
    protected PaintedControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Font = Theme.Body;
    }

    protected bool Hovered { get; private set; }
    protected bool Down { get; private set; }

    protected Color ParentBack => Draw.BackOf(Parent);

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(ParentBack);

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; Down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Down = false; Invalidate(); }
}

/// <summary>Xếp các con theo chiều dọc, mỗi con rộng bằng khung; tự đặt chiều cao bằng tổng nội dung.</summary>
public class Stack : Panel
{
    private bool _arranging;

    public Stack()
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = Theme.S(Theme.Gap);

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_arranging)
            return;
        _arranging = true;
        try
        {
            var y = Padding.Top;
            var width = Math.Max(0, ClientSize.Width - Padding.Horizontal);
            foreach (Control child in Controls)
            {
                if (!child.Visible)
                    continue;
                child.SetBounds(Padding.Left + child.Margin.Left, y + child.Margin.Top, width - child.Margin.Horizontal, child.Height);
                y += child.Margin.Vertical + child.Height + Gap;
            }
            var height = (y > Padding.Top ? y - Gap : y) + Padding.Bottom;
            if (Height != height)
                Height = height;
        }
        finally { _arranging = false; }
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        e.Control!.Resize += (_, _) => PerformLayout();
        e.Control.VisibleChanged += (_, _) => PerformLayout();
    }

    public T Add<T>(T control) where T : Control
    {
        Controls.Add(control);
        return control;
    }
}

/// <summary>Chia ngang theo tỷ lệ; mỗi cột là một Stack. Chiều cao = cột cao nhất.</summary>
public sealed class Columns : Panel
{
    private readonly float[] _weights;
    private bool _arranging;

    public Columns(params float[] weights)
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        _weights = weights;
        Parts = weights.Select(_ => new Stack()).ToArray();
        Controls.AddRange(Parts);
        foreach (var part in Parts)
            part.Resize += (_, _) => PerformLayout();
    }

    public Stack[] Parts { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = Theme.S(Theme.Gap);

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_arranging)
            return;
        _arranging = true;
        try
        {
            var total = _weights.Sum();
            var free = ClientSize.Width - Gap * (Parts.Length - 1);
            var x = 0;
            for (var i = 0; i < Parts.Length; i++)
            {
                var w = i == Parts.Length - 1 ? ClientSize.Width - x : (int)(free * _weights[i] / total);
                Parts[i].SetBounds(x, 0, w, Parts[i].Height);
                x += w + Gap;
            }
            var height = Parts.Max(p => p.Height);
            if (Height != height)
                Height = height;
        }
        finally { _arranging = false; }
    }
}

/// <summary>Một hàng các ô nhập chia đều bề ngang (hoặc theo tỷ lệ); cao bằng ô cao nhất.</summary>
public sealed class HRow : Panel
{
    private readonly float[]? _weights;
    private bool _arranging;

    public HRow(params float[] weights)
    {
        _weights = weights.Length == 0 ? null : weights;
        BackColor = Theme.Surface;
    }

    public HRow Add(params Control[] controls)
    {
        Controls.AddRange(controls);
        foreach (var c in controls)
        {
            c.Resize += (_, _) => PerformLayout();
            c.VisibleChanged += (_, _) => PerformLayout();
        }
        return this;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_arranging)
            return;
        _arranging = true;
        try
        {
            var items = Controls.Cast<Control>().Where(c => c.Visible).ToList();
            if (items.Count == 0)
                return;
            var gap = Theme.S(12);
            var weights = items.Select((c, i) => _weights != null && i < _weights.Length ? _weights[i] : 1f).ToList();
            var free = Width - gap * (items.Count - 1);
            var x = 0;
            for (var i = 0; i < items.Count; i++)
            {
                var w = i == items.Count - 1 ? Width - x : (int)(free * weights[i] / weights.Sum());
                items[i].SetBounds(x, 0, w, items[i].Height);
                x += w + gap;
            }
            var height = items.Max(c => c.Height);
            if (Height != height)
                Height = height;
        }
        finally { _arranging = false; }
    }
}

/// <summary>Nhãn tiêu đề nhóm trong hộp thoại ("THÔNG TIN", "LỊCH & NHẮC NHỞ").</summary>
public sealed class SectionLabel : Label
{
    public SectionLabel(string text, string? hint = null)
    {
        Text = hint is null ? text : text + Environment.NewLine + hint;
        Font = Theme.SmallStrong;
        ForeColor = Theme.Muted;
        BackColor = Theme.Surface;
        UseMnemonic = false;
        AutoSize = false;
        Height = Theme.S(hint is null ? 34 : 50);
        TextAlign = ContentAlignment.BottomLeft;
        Padding = new Padding(0, 0, 0, Theme.S(6));
    }
}

/// <summary>Dải thông báo trong form (thông tin / cảnh báo) có icon.</summary>
public sealed class Banner : Control
{
    private readonly bool _warning;

    public Banner(string text, bool warning = false)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Text = text;
        _warning = warning;
        Height = Theme.S(46);
        BackColor = Theme.Surface;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Draw.BackOf(Parent));
        Draw.Smooth(g);
        var (fore, back) = _warning ? (Theme.Warning, Theme.WarningSoft) : (Theme.OnPrimarySoft, Theme.PrimarySoft);
        Draw.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(10), back);
        Draw.Glyph(g, _warning ? Icons.Warning : Icons.Info, Theme.Icon(10f), fore, new Rectangle(Theme.S(12), 0, Theme.S(18), Height));
        Draw.Text(g, Text, Theme.Small, Draw.Shade(fore, -0.1), new Rectangle(Theme.S(40), Theme.S(4), Width - Theme.S(50), Height - Theme.S(8)),
            Draw.Wrap | TextFormatFlags.VerticalCenter);
    }
}

/// <summary>Lưới thẻ co giãn: số cột tính theo chiều rộng tối thiểu của thẻ; mỗi hàng cao bằng thẻ cao nhất.</summary>
public sealed class CardGrid : Panel
{
    private bool _arranging;

    public CardGrid(int minItemWidth)
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        MinItemWidth = Theme.S(minItemWidth);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int MinItemWidth { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = Theme.S(Theme.Gap);

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_arranging)
            return;
        _arranging = true;
        try
        {
            var items = Controls.Cast<Control>().Where(c => c.Visible).ToList();
            var columns = Math.Max(1, (ClientSize.Width + Gap) / (MinItemWidth + Gap));
            var width = (ClientSize.Width - Gap * (columns - 1)) / columns;
            var y = 0;
            for (var i = 0; i < items.Count; i += columns)
            {
                var row = items.Skip(i).Take(columns).ToList();
                var rowHeight = row.Max(c => c.Height);
                for (var j = 0; j < row.Count; j++)
                    row[j].SetBounds(j * (width + Gap), y, width, row[j].Height);
                y += rowHeight + Gap;
            }
            var height = Math.Max(0, y - Gap);
            if (Height != height)
                Height = height;
        }
        finally { _arranging = false; }
    }
}

/// <summary>Vùng cuộn của trang: chứa một Stack luôn rộng bằng khung nhìn.</summary>
public sealed class ScrollHost : Panel
{
    public ScrollHost()
    {
        AutoScroll = true;
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        Content = new Stack { Location = Point.Empty };
        Controls.Add(Content);
        Content.Resize += (_, _) => FitWidth();
    }

    public Stack Content { get; }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitWidth();
    }

    private void FitWidth()
    {
        // Chừa sẵn bề rộng thanh cuộn dọc để không bao giờ phát sinh thanh cuộn ngang.
        var width = Width - SystemInformation.VerticalScrollBarWidth - 1;
        if (Content.Width != width)
            Content.Width = width;
    }
}

/// <summary>Thẻ trắng bo góc có bóng nhẹ; nội dung đặt trong Padding (đã chừa chỗ cho bóng).</summary>
public class Card : Panel
{
    public static Padding Inset => new(Theme.S(2), Theme.S(1), Theme.S(2), Theme.S(4));

    public Card(int padding = 20)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Theme.Surface;
        var p = Theme.S(padding);
        Padding = new Padding(p + Inset.Left, p + Inset.Top, p + Inset.Right, p + Inset.Bottom);
    }

    protected RectangleF Box => new(Inset.Left, Inset.Top, Width - Inset.Horizontal, Height - Inset.Vertical);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Draw.BackOf(Parent));
        Draw.Smooth(g);
        Draw.Shadow(g, Box, Theme.S(Theme.RadiusCard));
        Draw.Fill(g, Box, Theme.S(Theme.RadiusCard), Theme.Surface);
        Draw.Stroke(g, Box, Theme.S(Theme.RadiusCard), Theme.Border);
    }
}

/// <summary>Thẻ có tiêu đề (và hành động tùy chọn bên phải), thân là một Stack tự co theo nội dung.</summary>
public sealed class SectionCard : Card
{
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly FlowLayoutPanel? _actions;
    private bool _arranging;

    public SectionCard(string title, string? subtitle = null, int padding = 20) : base(padding)
    {
        _title = new Label { Text = title, Font = Theme.Title, ForeColor = Theme.Text, AutoSize = true, UseMnemonic = false, BackColor = Theme.Surface };
        _subtitle = new Label
        {
            Text = subtitle ?? "", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, UseMnemonic = false, BackColor = Theme.Surface,
            Visible = subtitle != null,
        };
        _actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Theme.Surface, Margin = Padding.Empty, Size = Size.Empty };
        Body = new Stack { BackColor = Theme.Surface, Gap = Theme.S(10) };
        Controls.AddRange([_title, _subtitle, _actions, Body]);
        Body.Resize += (_, _) => PerformLayout();
        _actions.Resize += (_, _) => PerformLayout();
    }

    public Stack Body { get; }

    /// <summary>Kích thước thật của một hàng nút (FlowLayoutPanel tự co có thể báo sai trước khi có handle).</summary>
    internal static Size Measure(FlowLayoutPanel panel)
    {
        var visible = panel.Controls.Cast<Control>().Where(c => c.Visible).ToList();
        if (visible.Count == 0)
            return Size.Empty;
        Size Pref(Control c) => c.AutoSize ? c.GetPreferredSize(Size.Empty) : c.Size;
        return new Size(visible.Sum(c => Pref(c).Width + c.Margin.Horizontal), visible.Max(c => Pref(c).Height + c.Margin.Vertical));
    }

    public string Subtitle
    {
        get => _subtitle.Text;
        set { _subtitle.Text = value; _subtitle.Visible = value.Length > 0; PerformLayout(); }
    }

    public void AddAction(Control control)
    {
        control.Margin = new Padding(Theme.S(6), 0, 0, 0);
        _actions!.Controls.Add(control);
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_arranging || _actions is null) // base Card đặt Padding trong constructor, trước khi các con được tạo
            return;
        _arranging = true;
        try
        {
            var left = Padding.Left;
            var width = Width - Padding.Horizontal;
            var actions = Measure(_actions);
            _actions.Size = actions;
            var textWidth = Math.Max(Theme.S(60), width - actions.Width - Theme.S(12));
            _title.MaximumSize = _subtitle.MaximumSize = new Size(textWidth, 0);
            var titleHeight = _title.GetPreferredSize(new Size(textWidth, 0)).Height;
            var subtitleHeight = _subtitle.Visible ? _subtitle.GetPreferredSize(new Size(textWidth, 0)).Height + Theme.S(2) : 0;
            var headerHeight = Math.Max(actions.Height, titleHeight + subtitleHeight);
            _actions.Location = new Point(Padding.Left + width - actions.Width, Padding.Top + (headerHeight - actions.Height) / 2);
            _title.Location = new Point(left, Padding.Top + (headerHeight - titleHeight - subtitleHeight) / 2);
            _subtitle.Location = new Point(left, _title.Top + titleHeight + Theme.S(2));
            var top = Padding.Top + headerHeight + Theme.S(14);
            Body.SetBounds(left, top, width, Body.Height);
            var height = top + Body.Height + Padding.Bottom;
            if (Height != height)
                Height = height;
        }
        finally { _arranging = false; }
    }
}

/// <summary>Đầu trang: tiêu đề lớn, dòng mô tả, nhóm nút bên phải.</summary>
public sealed class PageHeader : Panel
{
    private readonly FlowLayoutPanel? _actions;

    public PageHeader(string title, string subtitle = "")
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Title = title;
        Subtitle = subtitle;
        Height = Theme.S(64);
        _actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Theme.Bg, Size = Size.Empty };
        Controls.Add(_actions);
        _actions.Resize += (_, _) => PlaceActions();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; }

    private string _subtitle = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Subtitle
    {
        get => _subtitle;
        set { _subtitle = value; Invalidate(); }
    }

    /// <summary>Thêm nút từ phải sang trái (nút thêm trước nằm ngoài cùng bên phải).</summary>
    public void AddAction(Control control)
    {
        control.Margin = new Padding(Theme.S(8), 0, 0, 0);
        _actions!.Controls.Add(control);
        PlaceActions();
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        PlaceActions();
    }

    private void PlaceActions()
    {
        if (_actions is null)
            return;
        var size = SectionCard.Measure(_actions);
        _actions.Size = size;
        _actions.Location = new Point(Width - size.Width - Padding.Right, (Height - size.Height) / 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var titleHeight = Draw.Measure(Title, Theme.H1).Height;
        var top = (Height - titleHeight - (Subtitle.Length > 0 ? Theme.S(20) : 0)) / 2;
        Draw.Text(e.Graphics, Title, Theme.H1, Theme.Text, new Rectangle(0, top, Width - (_actions?.Width ?? 0) - Padding.Right - Theme.S(16), titleHeight));
        if (Subtitle.Length > 0)
            Draw.Text(e.Graphics, Subtitle, Theme.Body, Theme.Text2, new Rectangle(0, top + titleHeight, Width - (_actions?.Width ?? 0) - Padding.Right - Theme.S(16), Theme.S(22)));
    }
}

/// <summary>Trạng thái rỗng: icon trong vòng tròn nhạt, tiêu đề, lời gợi ý và (tùy chọn) một nút hành động.</summary>
public sealed class EmptyState : Panel
{
    private readonly string _glyph;
    private readonly string _title;
    private readonly string _text;
    private readonly bool _emoji;

    public EmptyState(string glyph, string title, string text, Control? action = null, bool emoji = false, int height = 220)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        (_glyph, _title, _text, _emoji) = (glyph, title, text, emoji);
        BackColor = Theme.Surface;
        Height = Theme.S(height);
        if (action != null)
        {
            Controls.Add(action);
            Resize += (_, _) => action.Location = new Point((Width - action.Width) / 2, Height - action.Height - Theme.S(18));
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var size = Theme.S(56);
        var circle = new Rectangle((Width - size) / 2, Theme.S(18), size, size);
        using (var brush = new SolidBrush(Theme.PrimarySoft))
            g.FillEllipse(brush, circle);
        Draw.Glyph(g, _glyph, _emoji ? Theme.Emoji(18) : Theme.Icon(18), Theme.Primary, circle);
        Draw.Text(g, _title, Theme.Title, Theme.Text, new Rectangle(0, circle.Bottom + Theme.S(12), Width, Theme.S(24)), Draw.Center);
        Draw.Text(g, _text, Theme.Body, Theme.Text2,
            new Rectangle(Theme.S(24), circle.Bottom + Theme.S(38), Width - Theme.S(48), Theme.S(44)), Draw.Wrap | TextFormatFlags.HorizontalCenter);
    }
}
