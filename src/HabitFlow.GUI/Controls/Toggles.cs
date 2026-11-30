using System.ComponentModel;
using HabitFlow.Domain;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>Nhóm nút chọn một (Ngày | Tuần | Tháng); viên chọn trượt mượt sang lựa chọn mới.</summary>
public sealed class Segmented : PaintedControl
{
    private readonly string[] _items;
    private int _selected;
    private float _pillX, _pillW;
    private int _hoverIndex = -1;

    public Segmented(params string[] items)
    {
        _items = items;
        SetStyle(ControlStyles.Selectable, true);
        Font = Theme.BodyStrong;
        Cursor = Cursors.Hand;
        Height = Theme.S(36);
        Width = Widths().Sum() + Theme.S(8);
    }

    public event EventHandler? SelectedIndexChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _items.Length)
                return;
            _selected = value;
            var (x, w) = Slot(value);
            var (fromX, fromW) = (_pillX, _pillW);
            if (!IsHandleCreated)
                (_pillX, _pillW) = (x, w);
            else
                Animator.Run(this, "pill", 220, t => { _pillX = fromX + (float)((x - fromX) * t); _pillW = fromW + (float)((w - fromW) * t); Invalidate(); });
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int[] Widths() => _items.Select(i => Draw.Measure(i, Theme.BodyStrong).Width + Theme.S(18)).ToArray();

    private (float X, float W) Slot(int index)
    {
        var widths = Widths();
        var x = Theme.S(4) + widths.Take(index).Sum();
        return (x, widths[index]);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        (_pillX, _pillW) = Slot(_selected);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var radius = Theme.S(Theme.RadiusControl);
        Draw.Fill(g, new RectangleF(0, 0, Width, Height), radius, Theme.Hover);
        if (_pillW <= 0)
            (_pillX, _pillW) = Slot(_selected);
        var pill = new RectangleF(_pillX, Theme.S(4), _pillW, Height - Theme.S(8));
        Draw.Shadow(g, pill, radius - 2);
        Draw.Fill(g, pill, radius - 2, Theme.Surface);
        if (Focused && ShowFocusCues)
            Draw.Stroke(g, pill, radius - 2, Draw.Alpha(Theme.Primary, 150), 1.5f);
        for (var i = 0; i < _items.Length; i++)
        {
            var (x, w) = Slot(i);
            var color = i == _selected ? Theme.Text : i == _hoverIndex ? Theme.Text : Theme.Text2;
            Draw.Text(g, _items[i], i == _selected ? Theme.BodyStrong : Theme.Body, color, new Rectangle((int)x, 0, (int)w, Height), Draw.Center);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = Enumerable.Range(0, _items.Length).FirstOrDefault(i => Slot(i) is var s && e.X >= s.X && e.X < s.X + s.W, -1);
        if (index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        Focus();
        if (_hoverIndex >= 0)
            SelectedIndex = _hoverIndex;
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left) SelectedIndex = Math.Max(0, _selected - 1);
        if (e.KeyCode == Keys.Right) SelectedIndex = Math.Min(_items.Length - 1, _selected + 1);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>Hàng "chip" lọc chọn một (Tất cả · Sức khỏe · Học tập…), có chấm màu và số đếm.</summary>
public sealed class ChipBar : PaintedControl
{
    private sealed record Chip(string Key, string Text, int? Count, Color? Dot);

    private readonly List<Chip> _chips = [];
    private readonly List<RectangleF> _boxes = [];
    private int _hoverIndex = -1;

    public ChipBar()
    {
        Height = Theme.S(34);
        Cursor = Cursors.Hand;
    }

    public event EventHandler? SelectedChanged;

    public string SelectedKey { get; private set; } = "";

    public void SetChips(IEnumerable<(string Key, string Text, int? Count, Color? Dot)> chips)
    {
        _chips.Clear();
        _chips.AddRange(chips.Select(c => new Chip(c.Key, c.Text, c.Count, c.Dot)));
        if (_chips.All(c => c.Key != SelectedKey))
            SelectedKey = _chips.FirstOrDefault()?.Key ?? "";
        Invalidate();
    }

    public void Select(string key)
    {
        if (key == SelectedKey || _chips.All(c => c.Key != key))
            return;
        SelectedKey = key;
        Invalidate();
        SelectedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        _boxes.Clear();
        float x = 0;
        for (var i = 0; i < _chips.Count; i++)
        {
            var chip = _chips[i];
            var selected = chip.Key == SelectedKey;
            var label = chip.Count is { } n ? $"{chip.Text}  {n}" : chip.Text;
            var dot = chip.Dot is null ? 0 : Theme.S(16);
            var w = Draw.Measure(label, Theme.BodyStrong).Width + Theme.S(14) + dot;
            var box = new RectangleF(x, Theme.S(1), w, Height - Theme.S(2));
            _boxes.Add(box);
            var back = selected ? Theme.Text : i == _hoverIndex ? Theme.Hover : Theme.Surface;
            Draw.Fill(g, box, box.Height / 2, back);
            if (!selected)
                Draw.Stroke(g, box, box.Height / 2, Theme.Border);
            if (chip.Dot is { } c)
            {
                using var brush = new SolidBrush(c);
                var s = Theme.S(8);
                g.FillEllipse(brush, x + Theme.S(13), box.Y + (box.Height - s) / 2, s, s);
            }
            Draw.Text(g, label, selected ? Theme.BodyStrong : Theme.Body, selected ? Color.White : Theme.Text2,
                Rectangle.Round(new RectangleF(x + dot, box.Y, w - dot, box.Height)), Draw.Center);
            x += w + Theme.S(8);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = _boxes.FindIndex(b => b.Contains(e.Location));
        if (index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverIndex >= 0)
            Select(_chips[_hoverIndex].Key);
    }
}

/// <summary>Công tắc bật/tắt có chuyển động.</summary>
public sealed class Switch : PaintedControl
{
    private bool _checked;
    private float _knob;

    public Switch()
    {
        SetStyle(ControlStyles.Selectable, true);
        Size = new Size(Theme.S(40), Theme.S(22));
        Cursor = Cursors.Hand;
    }

    public event EventHandler? CheckedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;
            _checked = value;
            var from = _knob;
            Animator.Run(this, "knob", 180, t => { _knob = from + (float)(((value ? 1 : 0) - from) * t); Invalidate(); });
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetSilently(bool value)
    {
        _checked = value;
        _knob = value ? 1 : 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var track = new RectangleF(0, 0, Width, Height);
        Draw.Fill(g, track, Height / 2f, Draw.Blend(Theme.BorderStrong, Theme.Primary, _knob));
        var pad = Theme.S(3);
        var size = Height - pad * 2;
        var x = pad + (Width - size - pad * 2) * _knob;
        using var brush = new SolidBrush(Color.White);
        g.FillEllipse(brush, x, pad, size, size);
        if (Focused && ShowFocusCues)
            Draw.Stroke(g, RectangleF.Inflate(track, 1, 1), Height / 2f + 1, Draw.Alpha(Theme.Primary, 120), 2);
    }

    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); Focus(); Checked = !Checked; }

    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space) Checked = !Checked; }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>Chọn các thứ trong tuần (T2…CN) bằng các nút tròn.</summary>
public sealed class WeekdayPicker : PaintedControl
{
    public static readonly DayOfWeek[] Order =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private readonly HashSet<DayOfWeek> _days = [];
    private int _hoverIndex = -1;

    public WeekdayPicker()
    {
        Height = Theme.S(38);
        Cursor = Cursors.Hand;
    }

    public event EventHandler? Changed;

    public IReadOnlyCollection<DayOfWeek> Days => _days;

    public void SetDays(IEnumerable<DayOfWeek> days)
    {
        _days.Clear();
        _days.UnionWith(days);
        Invalidate();
    }

    private RectangleF Box(int i)
    {
        var size = Height - Theme.S(2);
        var gap = Math.Max(Theme.S(6), (Width - size * 7) / 6f);
        return new RectangleF(i * (size + gap), 1, size, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        for (var i = 0; i < 7; i++)
        {
            var box = Box(i);
            var on = _days.Contains(Order[i]);
            using (var brush = new SolidBrush(on ? Theme.Primary : i == _hoverIndex ? Theme.Hover : Theme.Surface))
                g.FillEllipse(brush, box);
            if (!on)
                using (var pen = new Pen(Theme.Border))
                    g.DrawEllipse(pen, box);
            Draw.Text(g, Order[i].ToVietnameseShort(), Theme.SmallStrong, on ? Color.White : Theme.Text2, Rectangle.Round(box), Draw.Center);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = Enumerable.Range(0, 7).FirstOrDefault(i => Box(i).Contains(e.Location), -1);
        if (index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverIndex < 0)
            return;
        var day = Order[_hoverIndex];
        if (!_days.Remove(day))
            _days.Add(day);
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Bảng màu tròn để chọn màu danh mục.</summary>
public sealed class SwatchPicker : PaintedControl
{
    private readonly Color[] _colors = Theme.CategoryColors.Select(ColorTranslator.FromHtml).ToArray();
    private int _hoverIndex = -1;

    public SwatchPicker()
    {
        Height = Theme.S(32);
        Cursor = Cursors.Hand;
        Value = _colors[0];
    }

    public event EventHandler? Changed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Value { get; set; }

    private RectangleF Box(int i) => new(i * Theme.S(34) + Theme.S(3), Theme.S(3), Theme.S(26), Theme.S(26));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        for (var i = 0; i < _colors.Length; i++)
        {
            var box = Box(i);
            var selected = _colors[i].ToArgb() == Value.ToArgb();
            if (selected || i == _hoverIndex)
                using (var ring = new Pen(selected ? _colors[i] : Theme.BorderStrong, Theme.S(2f)))
                    g.DrawEllipse(ring, RectangleF.Inflate(box, Theme.S(2.5f), Theme.S(2.5f)));
            using var brush = new SolidBrush(_colors[i]);
            g.FillEllipse(brush, box);
            if (selected)
                Draw.Glyph(g, Icons.Check, Theme.Icon(8.25f), Color.White, Rectangle.Round(box));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = Enumerable.Range(0, _colors.Length).FirstOrDefault(i => Box(i).Contains(e.Location), -1);
        if (index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverIndex < 0)
            return;
        Value = _colors[_hoverIndex];
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Lưới chọn biểu tượng thói quen; icon tô theo màu danh mục đang chọn.</summary>
public sealed class IconPicker : PaintedControl
{
    private const int Columns = 10;
    private int _hoverIndex = -1;

    public IconPicker()
    {
        Cursor = Cursors.Hand;
        Height = Rows * Tile + (Rows - 1) * Theme.S(6);
    }

    private static int Rows => (HabitIcons.All.Length + Columns - 1) / Columns;

    private static int Tile => Theme.S(38);

    public event EventHandler? Changed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value { get; set; } = Domain.Habit.DefaultIcon;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Tint { get; set; } = Theme.Primary;

    private RectangleF Box(int i)
    {
        var gap = Math.Max(Theme.S(4), (Width - Tile * Columns) / (Columns - 1f));
        return new RectangleF(i % Columns * (Tile + gap), i / Columns * (Tile + Theme.S(6)), Tile, Tile);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        for (var i = 0; i < HabitIcons.All.Length; i++)
        {
            var icon = HabitIcons.All[i];
            var box = Box(i);
            var selected = icon.Key == Value;
            Draw.Fill(g, box, Theme.S(10), selected ? Draw.Tint(Tint, 0.85) : i == _hoverIndex ? Theme.Hover : Theme.SurfaceAlt);
            if (selected)
                Draw.Stroke(g, box, Theme.S(10), Tint, 1.5f);
            Draw.Glyph(g, icon.Emoji, Theme.Emoji(13), selected ? Tint : Theme.Text2, Rectangle.Round(box));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = Enumerable.Range(0, HabitIcons.All.Length).FirstOrDefault(i => Box(i).Contains(e.Location), -1);
        if (index == _hoverIndex)
            return;
        _hoverIndex = index;
        Invalidate();
        Tips.SetToolTip(this, index >= 0 ? HabitIcons.All[index].Label : null);
    }

    private static readonly ToolTip Tips = new() { InitialDelay = 300 };

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverIndex < 0)
            return;
        Value = HabitIcons.All[_hoverIndex].Key;
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
