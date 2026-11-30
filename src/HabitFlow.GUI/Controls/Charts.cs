using System.ComponentModel;
using System.Drawing.Drawing2D;
using HabitFlow.Domain;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>Vòng tiến độ (0–1) chạy mượt tới giá trị mới; giữa vòng là chữ lớn + chữ phụ.</summary>
public sealed class ProgressRing : PaintedControl
{
    private float _shown;

    public ProgressRing(int size = 120, int thickness = 12)
    {
        Size = new Size(Theme.S(size), Theme.S(size));
        Thickness = Theme.S(thickness);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float Thickness { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Color { get; set; } = Theme.Primary;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string CenterText { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SubText { get; set; } = "";

    public void SetValue(float value)
    {
        var from = _shown;
        var to = Math.Clamp(value, 0, 1);
        Animator.Run(this, "ring", 700, t => { _shown = from + (float)((to - from) * t); Invalidate(); });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var r = new RectangleF(Thickness / 2 + 1, Thickness / 2 + 1, Width - Thickness - 2, Height - Thickness - 2);
        using (var track = new Pen(Theme.Hover, Thickness))
            g.DrawEllipse(track, r);
        if (_shown > 0.002f)
        {
            using var pen = new Pen(Color, Thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(pen, r, -90, 360 * _shown);
        }
        var big = Width >= Theme.S(90) ? Theme.H2 : Theme.BodyStrong;
        var bigH = Draw.Measure(CenterText, big).Height;
        var subH = SubText.Length > 0 ? Theme.S(16) : 0;
        var top = (Height - bigH - subH) / 2;
        Draw.Text(g, CenterText, big, Theme.Text, new Rectangle(0, top, Width, bigH), Draw.Center);
        if (subH > 0)
            Draw.Text(g, SubText, Theme.Caption, Theme.Muted, new Rectangle(0, top + bigH - Theme.S(2), Width, subH), Draw.Center);
    }
}

/// <summary>Thanh tiến độ bo tròn, chạy mượt.</summary>
public sealed class ProgressLine : PaintedControl
{
    private float _shown;

    public ProgressLine(int height = 8) => Height = Theme.S(height);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Color { get; set; } = Theme.Primary;

    public void SetValue(float value, bool animate = true)
    {
        var to = Math.Clamp(value, 0, 1);
        if (!animate)
        {
            _shown = to;
            Invalidate();
            return;
        }
        var from = _shown;
        Animator.Run(this, "line", 650, t => { _shown = from + (float)((to - from) * t); Invalidate(); });
    }

    protected override void OnPaint(PaintEventArgs e) => PaintBar(e.Graphics, new RectangleF(0, 0, Width, Height), _shown, Color);

    public static void PaintBar(Graphics g, RectangleF r, float value, Color color)
    {
        Draw.Smooth(g);
        Draw.Fill(g, r, r.Height / 2, Theme.Hover);
        if (value > 0.001f)
            Draw.Fill(g, new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * value), r.Height), r.Height / 2, color);
    }
}

/// <summary>Một điểm dữ liệu theo ngày cho biểu đồ.</summary>
public sealed record DayPoint(DateOnly Day, CompletionStats Stats, bool IsFuture);

/// <summary>Cột tỷ lệ hoàn thành 7 ngày trong tuần; hôm nay tô màu nhấn, ngày chưa tới là cột rỗng.</summary>
public sealed class WeekBars : PaintedControl
{
    private IReadOnlyList<DayPoint> _days = [];
    private float[] _shown = [];
    private int _hoverIndex = -1;
    private readonly ToolTip _tip = new() { InitialDelay = 150 };

    public WeekBars() => Height = Theme.S(170);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateOnly Today { get; set; }

    /// <summary>Khóa nhớ chiều cao cột giữa các lần nạp lại: cột chỉ chạy khi số liệu của ngày đó đổi.</summary>
    public string? MemoryKey { get; set; }

    public void SetData(IReadOnlyList<DayPoint> days)
    {
        _days = days;
        var to = days.Select(d => (float)((d.Stats.Rate ?? 0) / 100m)).ToArray();
        var from = days.Select((d, i) => MemoryKey is null ? to[i] : Animator.Swap($"{MemoryKey}.{d.Day}", to[i]) ?? to[i]).ToArray();
        _shown = from.ToArray();
        if (from.SequenceEqual(to))
            Invalidate();
        else
            Animator.Run(this, "bars", 450, t =>
            {
                for (var i = 0; i < to.Length; i++)
                    _shown[i] = from[i] + (float)((to[i] - from[i]) * t);
                Invalidate();
            });
    }

    private RectangleF Slot(int i)
    {
        var w = Width / 7f;
        return new RectangleF(i * w, 0, w, Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var plotTop = Theme.S(22);
        var plotBottom = Height - Theme.S(26);
        var plotHeight = plotBottom - plotTop;
        using (var grid = new Pen(Theme.Divider) { DashStyle = DashStyle.Dash })
            foreach (var level in new[] { 0f, 0.5f, 1f })
                g.DrawLine(grid, 0, plotBottom - plotHeight * level, Width, plotBottom - plotHeight * level);
        for (var i = 0; i < _days.Count; i++)
        {
            var d = _days[i];
            var slot = Slot(i);
            var barW = Math.Min(Theme.S(30), slot.Width * 0.5f);
            var x = slot.X + (slot.Width - barW) / 2;
            var isToday = d.Day == Today;
            var rate = i < _shown.Length ? _shown[i] : 0f;
            if (d.IsFuture || d.Stats.Due == 0)
            {
                using var pen = new Pen(Theme.BorderStrong) { DashStyle = DashStyle.Dot };
                using var path = Draw.Rounded(new RectangleF(x, plotBottom - Theme.S(18), barW, Theme.S(18)), Theme.S(6));
                g.DrawPath(pen, path);
            }
            else
            {
                Draw.Fill(g, new RectangleF(x, plotTop, barW, plotHeight), Theme.S(7), Theme.SurfaceAlt);
                var h = Math.Max(Theme.S(6), plotHeight * rate);
                var color = isToday ? Theme.Primary : i == _hoverIndex ? Theme.Accent.Hover : Draw.Blend(Theme.Primary, Color.White, 0.45);
                Draw.Fill(g, new RectangleF(x, plotBottom - h, barW, h), Theme.S(7), color);
                if (isToday || i == _hoverIndex)
                    Draw.Text(g, d.Stats.RateText, Theme.Caption, isToday ? Theme.Primary : Theme.Text2,
                        new Rectangle((int)slot.X, (int)(plotBottom - h) - Theme.S(18), (int)slot.Width, Theme.S(16)), Draw.Center);
            }
            var label = d.Day.ToDateTime(TimeOnly.MinValue).DayOfWeek.ToVietnameseShort();
            var labelRect = new Rectangle((int)slot.X, plotBottom + Theme.S(6), (int)slot.Width, Theme.S(18));
            if (isToday)
            {
                var pill = new RectangleF(slot.X + slot.Width / 2 - Theme.S(16), labelRect.Y - 1, Theme.S(32), Theme.S(19));
                Draw.Fill(g, pill, pill.Height / 2, Theme.PrimarySoft);
            }
            Draw.Text(g, label, isToday ? Theme.SmallStrong : Theme.Small, isToday ? Theme.OnPrimarySoft : Theme.Muted, labelRect, Draw.Center);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = _days.Count == 0 ? -1 : Math.Clamp((int)(e.X / (Width / 7f)), 0, _days.Count - 1);
        if (index == _hoverIndex)
            return;
        _hoverIndex = index;
        Invalidate();
        if (index >= 0)
        {
            var d = _days[index];
            var day = d.Day.ToDateTime(TimeOnly.MinValue);
            var text = d.IsFuture ? "chưa tới" : d.Stats.Due == 0 ? "không có lượt đến hạn" : $"{d.Stats.Done}/{d.Stats.Due} lượt · {d.Stats.RateText}";
            _tip.SetToolTip(this, $"{Format.Weekday(day.DayOfWeek)} {day:dd/MM}: {text}");
        }
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; base.OnMouseLeave(e); }
}

/// <summary>Đường xu hướng tỷ lệ hoàn thành theo ngày (vùng tô nhạt), rê chuột xem chi tiết từng ngày.</summary>
public sealed class TrendChart : PaintedControl
{
    private IReadOnlyList<DayPoint> _points = [];
    private int _hoverIndex = -1;
    private float _reveal;

    public TrendChart() => Height = Theme.S(230);

    /// <summary>Mỗi điểm là một tuần (bắt đầu Thứ Hai) thay vì một ngày.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Weekly { get; set; }

    public void SetData(IReadOnlyList<DayPoint> points)
    {
        _points = points;
        _reveal = 1;
        Invalidate();
    }

    private RectangleF Plot => new(Theme.S(40), Theme.S(12), Width - Theme.S(52), Height - Theme.S(42));

    private PointF At(int i, float rate)
    {
        var p = Plot;
        var x = _points.Count <= 1 ? p.X + p.Width / 2 : p.X + p.Width * i / (_points.Count - 1);
        return new PointF(x, p.Bottom - p.Height * rate);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var p = Plot;
        using (var grid = new Pen(Theme.Divider))
            foreach (var level in new[] { 0, 25, 50, 75, 100 })
            {
                var y = p.Bottom - p.Height * level / 100f;
                g.DrawLine(grid, p.X, y, p.Right, y);
                Draw.Text(g, $"{level}%", Theme.Caption, Theme.Muted, new Rectangle(0, (int)y - Theme.S(8), (int)p.X - Theme.S(8), Theme.S(16)), Draw.Right);
            }
        var known = _points.Select((d, i) => (d, i)).Where(x => !x.d.IsFuture && x.d.Stats.Rate.HasValue).ToList();
        if (known.Count == 0)
        {
            Draw.Text(g, "Chưa có dữ liệu trong khoảng này", Theme.Body, Theme.Muted, Rectangle.Round(p), Draw.Center);
            return;
        }
        var pts = known.Select(x => At(x.i, (float)(x.d.Stats.Rate!.Value / 100m))).ToArray();
        g.SetClip(new RectangleF(p.X - 4, 0, (p.Width + 8) * _reveal, Height));
        if (pts.Length > 1)
        {
            using var area = new GraphicsPath();
            area.AddLines(pts);
            area.AddLine(pts[^1], new PointF(pts[^1].X, p.Bottom));
            area.AddLine(new PointF(pts[^1].X, p.Bottom), new PointF(pts[0].X, p.Bottom));
            area.CloseFigure();
            using var fill = new LinearGradientBrush(new PointF(0, p.Y), new PointF(0, p.Bottom), Draw.Alpha(Theme.Primary, 60), Draw.Alpha(Theme.Primary, 4));
            g.FillPath(fill, area);
            using var pen = new Pen(Theme.Primary, Theme.S(2.2f)) { LineJoin = LineJoin.Round };
            g.DrawLines(pen, pts);
        }
        foreach (var pt in pts)
        {
            using var white = new SolidBrush(Theme.Surface);
            using var ring = new Pen(Theme.Primary, Theme.S(1.6f));
            var s = Theme.S(6f);
            g.FillEllipse(white, pt.X - s / 2, pt.Y - s / 2, s, s);
            g.DrawEllipse(ring, pt.X - s / 2, pt.Y - s / 2, s, s);
        }
        g.ResetClip();

        var step = Math.Max(1, _points.Count / 8);
        for (var i = 0; i < _points.Count; i += step)
            Draw.Text(g, _points[i].Day.ToString("dd/MM"), Theme.Caption, Theme.Muted,
                new Rectangle((int)At(i, 0).X - Theme.S(24), (int)p.Bottom + Theme.S(8), Theme.S(48), Theme.S(16)), Draw.Center);

        if (_hoverIndex >= 0 && _hoverIndex < _points.Count)
        {
            var d = _points[_hoverIndex];
            var x = At(_hoverIndex, 0).X;
            using (var cross = new Pen(Theme.BorderStrong) { DashStyle = DashStyle.Dash })
                g.DrawLine(cross, x, p.Y, x, p.Bottom);
            var text = d.IsFuture ? "Chưa tới" : d.Stats.Due == 0 ? "Không có lượt đến hạn" : $"{d.Stats.Done}/{d.Stats.Due} lượt · {d.Stats.RateText}";
            var title = Weekly ? $"Tuần {d.Day:dd/MM} – {d.Day.AddDays(6):dd/MM}" : $"{Format.Weekday(d.Day.ToDateTime(TimeOnly.MinValue).DayOfWeek)} {d.Day:dd/MM}";
            var w = Math.Max(Draw.Measure(title, Theme.SmallStrong).Width, Draw.Measure(text, Theme.Small).Width) + Theme.S(16);
            var bx = Math.Min(Math.Max(p.X, x + Theme.S(10)), p.Right - w);
            if (x + Theme.S(10) + w > p.Right) bx = x - w - Theme.S(10);
            var bubble = new RectangleF(bx, p.Y + Theme.S(4), w, Theme.S(44));
            Draw.Shadow(g, bubble, Theme.S(8), 2);
            Draw.Fill(g, bubble, Theme.S(8), Theme.Surface);
            Draw.Stroke(g, bubble, Theme.S(8), Theme.Border);
            Draw.Text(g, title, Theme.SmallStrong, Theme.Text, Rectangle.Round(new RectangleF(bubble.X + Theme.S(8), bubble.Y + Theme.S(4), w, Theme.S(18))));
            Draw.Text(g, text, Theme.Small, Theme.Text2, Rectangle.Round(new RectangleF(bubble.X + Theme.S(8), bubble.Y + Theme.S(22), w, Theme.S(18))));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_points.Count == 0)
            return;
        var p = Plot;
        var index = _points.Count == 1 ? 0 : (int)Math.Round((e.X - p.X) / p.Width * (_points.Count - 1));
        index = e.X < p.X - Theme.S(10) || e.X > p.Right + Theme.S(10) ? -1 : Math.Clamp(index, 0, _points.Count - 1);
        if (index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; base.OnMouseLeave(e); }
}

/// <summary>Một dòng xếp hạng: icon, tên, phụ đề, giá trị % và thanh.</summary>
public sealed record RankItem(string Emoji, Color Color, string Name, string Caption, decimal? Rate);

/// <summary>Danh sách xếp hạng thói quen theo tỷ lệ (dùng cho "duy trì tốt nhất" / "hay bỏ lỡ").</summary>
public sealed class RankList : PaintedControl
{
    private IReadOnlyList<RankItem> _items = [];
    private float _grow;

    public RankList() => Height = Theme.S(52);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "Chưa có dữ liệu";

    public void SetData(IReadOnlyList<RankItem> items)
    {
        _items = items;
        Height = Math.Max(1, items.Count) * Theme.S(52);
        _grow = 1;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        if (_items.Count == 0)
        {
            Draw.Text(g, EmptyText, Theme.Body, Theme.Muted, ClientRectangle, Draw.Center);
            return;
        }
        var rowH = Theme.S(52);
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var y = i * rowH;
            var bubble = new Rectangle(0, y + Theme.S(8), Theme.S(36), Theme.S(36));
            using (var brush = new SolidBrush(Draw.Tint(item.Color, 0.86)))
                g.FillEllipse(brush, bubble);
            Draw.Glyph(g, item.Emoji, Theme.Emoji(11.25f), item.Color, bubble);
            var textX = bubble.Right + Theme.S(12);
            var valueW = Theme.S(56);
            Draw.Text(g, item.Name, Theme.BodyStrong, Theme.Text, new Rectangle(textX, y + Theme.S(6), Width - textX - valueW, Theme.S(20)));
            Draw.Text(g, item.Caption, Theme.Caption, Theme.Muted, new Rectangle(textX, y + Theme.S(24), Width - textX - valueW, Theme.S(16)));
            Draw.Text(g, item.Rate is { } r ? $"{r.ToString("0.#", Domain.Text.Vietnamese)}%" : "—", Theme.BodyStrong, Theme.Text,
                new Rectangle(Width - valueW, y + Theme.S(6), valueW, Theme.S(20)), Draw.Right);
            ProgressLine.PaintBar(g, new RectangleF(Width - valueW - Theme.S(90), y + Theme.S(29), Theme.S(90) + valueW, Theme.S(6)),
                (float)((item.Rate ?? 0) / 100m) * _grow, item.Color);
        }
    }
}

/// <summary>Một ô của heatmap lịch sử: ngày và trạng thái tổng hợp của ngày đó.</summary>
public sealed record HeatCell(DateOnly Day, int Due, int Done, bool Scheduled);

/// <summary>Heatmap kiểu "GitHub": mỗi cột là một tuần, mỗi ô là một ngày; màu đậm = hoàn thành.</summary>
public sealed class Heatmap : PaintedControl
{
    private IReadOnlyList<HeatCell> _cells = [];
    private readonly ToolTip _tip = new() { InitialDelay = 100 };
    private int _hoverIndex = -1;

    public Heatmap() => Height = Theme.S(7 * 18 + 26);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Color { get; set; } = Theme.Primary;

    public void SetData(IReadOnlyList<HeatCell> cells)
    {
        _cells = cells;
        Invalidate();
    }

    private RectangleF Box(int i)
    {
        var first = _cells[0].Day;
        var col = (i + ((int)first.DayOfWeek + 6) % 7) / 7;
        var row = ((int)_cells[i].Day.DayOfWeek + 6) % 7;
        var s = Theme.S(14);
        var gap = Theme.S(4);
        return new RectangleF(Theme.S(26) + col * (s + gap), Theme.S(18) + row * (s + gap), s, s);
    }

    private Color ColorOf(HeatCell c) => !c.Scheduled ? Theme.SurfaceAlt
        : c.Due == 0 ? Theme.Hover
        : c.Done >= c.Due ? Color
        : c.Done > 0 ? Draw.Tint(Color, 0.5)
        : Draw.Tint(Theme.Danger, 0.75);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_cells.Count == 0)
            return;
        var g = e.Graphics;
        Draw.Smooth(g);
        foreach (var (row, label) in new[] { (0, "T2"), (2, "T4"), (4, "T6") })
            Draw.Text(g, label, Theme.Caption, Theme.Muted, new Rectangle(0, Theme.S(18) + row * Theme.S(18), Theme.S(22), Theme.S(14)));
        var lastMonth = -1;
        for (var i = 0; i < _cells.Count; i++)
        {
            var box = Box(i);
            Draw.Fill(g, box, Theme.S(3), ColorOf(_cells[i]));
            if (i == _hoverIndex)
                Draw.Stroke(g, RectangleF.Inflate(box, 1, 1), Theme.S(3), Theme.Text, 1.2f);
            if (_cells[i].Day.Day <= 7 && _cells[i].Day.DayOfWeek == DayOfWeek.Monday && _cells[i].Day.Month != lastMonth)
            {
                lastMonth = _cells[i].Day.Month;
                Draw.Text(g, $"Th{lastMonth}", Theme.Caption, Theme.Muted, new Rectangle((int)box.X, 0, Theme.S(40), Theme.S(14)));
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = Enumerable.Range(0, _cells.Count).FirstOrDefault(i => Box(i).Contains(e.Location), -1);
        if (index == _hoverIndex)
            return;
        _hoverIndex = index;
        Invalidate();
        if (index < 0)
        {
            _tip.SetToolTip(this, null);
            return;
        }
        var c = _cells[index];
        var text = !c.Scheduled ? "Không có lịch" : c.Due == 0 ? "Chưa đến hạn" : $"Hoàn thành {c.Done}/{c.Due}";
        _tip.SetToolTip(this, $"{c.Day:dd/MM/yyyy}: {text}");
    }
}
