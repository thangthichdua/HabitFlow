using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>Một lựa chọn trong ô chọn; Id = null nghĩa là "Tất cả" / "Không chọn".</summary>
public sealed record Choice(int? Id, string Text, Color? Dot = null)
{
    public override string ToString() => Text;
}

/// <summary>
/// Ô nhập của Design System: nhãn phía trên, khung bo góc (viền màu nhấn khi đang nhập, đỏ khi lỗi),
/// dòng gợi ý / lỗi phía dưới. Guard gắn lỗi ValidationException vào đúng ô qua thuộc tính Error.
/// </summary>
public abstract class Field : Panel
{
    private string? _error;
    private readonly string? _hint;

    protected Field(string? caption, string? hint)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Caption = caption;
        _hint = hint;
        Frame = new FieldFrame(this);
        Controls.Add(Frame);
        BackColor = Theme.Surface;
        Height = CaptionHeight + FrameHeight + Theme.S(20);
    }

    protected FieldFrame Frame { get; }

    public string? Caption { get; }

    protected virtual int FrameHeight => Theme.S(38);

    private int CaptionHeight => Caption is null ? 0 : Theme.S(22);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Error
    {
        get => _error;
        set { _error = string.IsNullOrEmpty(value) ? null : value; Frame.Invalidate(); Invalidate(); }
    }

    public abstract void FocusInput();

    internal virtual bool HasFocus => ContainsFocus;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        Frame.SetBounds(0, CaptionHeight, Width, FrameHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Caption != null)
            Draw.Text(e.Graphics, Caption, Theme.SmallStrong, Theme.Text2, new Rectangle(0, 0, Width, Theme.S(18)));
        var message = _error ?? _hint;
        if (message != null)
            Draw.Text(e.Graphics, message, Theme.Caption, _error != null ? Theme.Danger : Theme.Muted,
                new Rectangle(0, CaptionHeight + FrameHeight + Theme.S(2), Width, Theme.S(17)));
    }

    /// <summary>Vẽ phần nội dung tự vẽ trong khung (ô chọn, ô ngày); ô văn bản dùng TextBox thật nên bỏ qua.</summary>
    internal virtual void PaintContent(Graphics g, Rectangle inner) { }

    internal virtual void OnFrameClick() => FocusInput();

    internal virtual void OnFrameKey(KeyEventArgs e) { }
}

/// <summary>Khung bo góc của Field; tự nhận focus khi Field không có TextBox (ô chọn, ô ngày).</summary>
public sealed class FieldFrame : Control
{
    private readonly Field _owner;
    private bool _hover;

    internal FieldFrame(Field owner)
    {
        _owner = owner;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Surface;
        Font = Theme.Body;
    }

    internal bool ReadOnlyLook { get; set; }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Draw.BackOf(Parent));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var box = new RectangleF(0, 0, Width, Height);
        var radius = Theme.S(Theme.RadiusControl);
        var focused = _owner.HasFocus;
        if (focused && _owner.Error is null)
            Draw.Fill(g, box, radius, Draw.Alpha(Theme.Primary, 40));
        var inner = RectangleF.Inflate(box, -Theme.S(focused ? 2.5f : 0), -Theme.S(focused ? 2.5f : 0));
        Draw.Fill(g, inner, radius - 1, ReadOnlyLook ? Theme.SurfaceAlt : Theme.Surface);
        var border = _owner.Error != null ? Theme.Danger : focused ? Theme.Primary : _hover ? Theme.BorderStrong : Theme.Border;
        Draw.Stroke(g, inner, radius - 1, border, focused || _owner.Error != null ? 1.5f : 1f);
        _owner.PaintContent(g, Rectangle.Round(RectangleF.Inflate(inner, -Theme.S(12), 0)));
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); _owner.OnFrameClick(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); _owner.OnFrameKey(e); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Space or Keys.Enter || base.IsInputKey(keyData);
}

/// <summary>Ô nhập chữ (một dòng hoặc nhiều dòng, mật khẩu, chỉ đọc).</summary>
public class TextField : Field
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    private readonly int _lines;

    public TextField(string? caption, string? placeholder = null, string? hint = null, bool password = false, int lines = 1) : base(caption, hint)
    {
        _lines = lines;
        Input = new TextBox
        {
            BorderStyle = BorderStyle.None, Font = Theme.Body, ForeColor = Theme.Text, BackColor = Theme.Surface,
            UseSystemPasswordChar = password, Multiline = lines > 1, ScrollBars = ScrollBars.None,
        };
        Frame.Controls.Add(Input);
        Frame.Resize += (_, _) => PlaceInput();
        Input.GotFocus += (_, _) => Frame.Invalidate();
        Input.LostFocus += (_, _) => Frame.Invalidate();
        Input.TextChanged += (_, _) => { if (Error != null) Error = null; };
        Height = (Caption is null ? 0 : Theme.S(22)) + FrameHeight + Theme.S(20);
        if (placeholder != null)
            Input.HandleCreated += (_, _) => SendMessage(Input.Handle, 0x1501, 1, placeholder); // EM_SETCUEBANNER
    }

    public TextBox Input { get; }

    protected override int FrameHeight => _lines > 1 ? Theme.S(20 * _lines + 18) : Theme.S(38);

    [AllowNull]
    public override string Text
    {
        get => Input.Text;
        set => Input.Text = value ?? "";
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ReadOnly
    {
        get => Input.ReadOnly;
        set
        {
            Input.ReadOnly = value;
            Frame.ReadOnlyLook = value;
            Input.BackColor = value ? Theme.SurfaceAlt : Theme.Surface;
            Frame.Invalidate();
        }
    }

    public override void FocusInput() => Input.Focus();

    internal override bool HasFocus => Input.Focused;

    private void PlaceInput()
    {
        var pad = Theme.S(12);
        if (Input.Multiline)
            Input.SetBounds(pad, Theme.S(9), Frame.Width - pad * 2 + Theme.S(4), Frame.Height - Theme.S(18));
        else
            Input.SetBounds(pad, (Frame.Height - Input.PreferredHeight) / 2 + 1, Frame.Width - pad * 2, Input.PreferredHeight);
    }
}

/// <summary>Ô nhập số thập phân theo kiểu Việt Nam (12,5); chấm cũng được hiểu là dấu thập phân.</summary>
public sealed class NumberField : TextField
{
    public NumberField(string? caption, string? hint = null, string? placeholder = null) : base(caption, placeholder, hint) =>
        Input.TextAlign = HorizontalAlignment.Left;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal? Value
    {
        get => Parse(Text);
        set => Text = value is { } v ? v.ToString("0.##", Domain.Text.Vietnamese) : "";
    }

    public static decimal? Parse(string? text) =>
        decimal.TryParse((text ?? "").Trim().Replace('.', ','), NumberStyles.Number, Domain.Text.Vietnamese, out var v) ? v : null;

    /// <summary>Đọc giá trị; sai định dạng thì báo lỗi ngay tại ô và trả về false.</summary>
    public bool TryRead(out decimal value, string what)
    {
        if (Value is { } v)
        {
            value = v;
            return true;
        }
        value = 0;
        Error = $"{what} phải là số (ví dụ 12 hoặc 12,5).";
        FocusInput();
        return false;
    }
}

/// <summary>Ô nhập giờ: chấp nhận 6, 630, 6:30, 06:30.</summary>
public sealed class TimeField : TextField
{
    public TimeField(string? caption, string? hint = null) : base(caption, "06:30", hint) =>
        Input.Leave += (_, _) => { if (Value is { } t) Text = t.ToString("HH:mm"); };

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimeOnly? Value
    {
        get => Parse(Text);
        set => Text = value?.ToString("HH:mm") ?? "";
    }

    public static TimeOnly? Parse(string? text)
    {
        var t = (text ?? "").Trim().Replace('.', ':').Replace('h', ':');
        if (!t.Contains(':') && int.TryParse(t, out var n))
            t = n < 100 ? $"{n}:00" : $"{n / 100}:{n % 100:00}";
        return TimeOnly.TryParseExact(t, ["H:mm", "HH:mm", "H:m", "H:"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var v) ? v : null;
    }

    public bool TryRead(out TimeOnly value)
    {
        if (Value is { } v)
        {
            value = v;
            return true;
        }
        value = default;
        Error = "Giờ phải có dạng HH:mm, ví dụ 06:30.";
        FocusInput();
        return false;
    }
}

/// <summary>Ô chọn một giá trị từ danh sách (menu thả xuống cùng kiểu với toàn ứng dụng).</summary>
public sealed class SelectField : Field
{
    private readonly List<Choice> _items = [];
    private int _index = -1;

    public SelectField(string? caption, string? hint = null) : base(caption, hint) => Frame.Cursor = Cursors.Hand;

    public event EventHandler? SelectionChanged;

    public IReadOnlyList<Choice> Items => _items;

    public Choice? Selected => _index >= 0 && _index < _items.Count ? _items[_index] : null;

    public int? SelectedId => Selected?.Id;

    public void SetItems(IEnumerable<Choice> items, int? select = null, bool keep = true)
    {
        var previous = keep ? Selected?.Id : null;
        _items.Clear();
        _items.AddRange(items);
        var target = select ?? previous;
        var index = _items.FindIndex(c => c.Id == target);
        _index = _items.Count == 0 ? -1 : Math.Max(0, index);
        Frame.Invalidate();
    }

    public void Select(int? id)
    {
        var index = _items.FindIndex(c => c.Id == id);
        if (index >= 0 && index != _index)
        {
            _index = index;
            Frame.Invalidate();
            Error = null;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public override void FocusInput() => Frame.Focus();

    internal override bool HasFocus => Frame.Focused;

    internal override void PaintContent(Graphics g, Rectangle inner)
    {
        var x = inner.X;
        if (Selected?.Dot is { } dot)
        {
            var s = Theme.S(10);
            using var brush = new SolidBrush(dot);
            g.FillEllipse(brush, x, inner.Y + (inner.Height - s) / 2, s, s);
            x += s + Theme.S(8);
        }
        Draw.Text(g, Selected?.Text ?? "Chọn…", Theme.Body, Selected is null ? Theme.Muted : Theme.Text,
            new Rectangle(x, inner.Y, inner.Right - x - Theme.S(20), inner.Height));
        Draw.Glyph(g, Icons.ChevronDown, Theme.Icon(8.25f), Theme.Text2, new Rectangle(inner.Right - Theme.S(14), inner.Y, Theme.S(14), inner.Height));
    }

    internal override void OnFrameClick()
    {
        Frame.Focus();
        var menu = MenuRenderer.Menu();
        var dots = _items.Any(i => i.Dot != null);
        menu.ShowImageMargin = false;
        foreach (var item in _items)
        {
            var choice = item;
            var entry = new ToolStripMenuItem(choice.Text.Replace("&", "&&"))
            {
                Padding = new Padding(Theme.S(2), Theme.S(5), Theme.S(2), Theme.S(5)),
                AccessibleDescription = choice == Selected ? MenuRenderer.Current : null,
                Font = choice == Selected ? Theme.BodyStrong : Theme.Body,
                Tag = dots ? new MenuRenderer.DotMark(choice.Dot) : null, // chấm màu vẽ trực tiếp, sắc nét, nằm trong vùng tô
                AutoSize = false,
                Width = Math.Max(Width, Theme.S(160)),
                Height = Theme.S(32),
            };
            entry.Click += (_, _) => Select(choice.Id);
            menu.Items.Add(entry);
        }
        menu.MinimumSize = new Size(Width, 0);
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(Frame, new Point(0, Frame.Height + Theme.S(4)));
    }

    internal override void OnFrameKey(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.F4)
            OnFrameClick();
        else if (e.KeyCode == Keys.Down && _index < _items.Count - 1)
            Select(_items[_index + 1].Id);
        else if (e.KeyCode == Keys.Up && _index > 0)
            Select(_items[_index - 1].Id);
    }
}

/// <summary>Ô chọn ngày: hiển thị dd/MM/yyyy, bấm mở lịch tháng.</summary>
public sealed class DateField : Field
{
    private DateOnly _value = DateOnly.FromDateTime(DateTime.Today);

    public DateField(string? caption, string? hint = null) : base(caption, hint) => Frame.Cursor = Cursors.Hand;

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateOnly Value
    {
        get => _value;
        set
        {
            if (_value == value)
                return;
            _value = value;
            Error = null;
            Frame.Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ReadOnly
    {
        get => Frame.ReadOnlyLook;
        set { Frame.ReadOnlyLook = value; Frame.Cursor = value ? Cursors.Default : Cursors.Hand; Frame.Invalidate(); }
    }

    public override void FocusInput() => Frame.Focus();

    internal override bool HasFocus => Frame.Focused;

    internal override void PaintContent(Graphics g, Rectangle inner)
    {
        Draw.Glyph(g, Icons.Calendar, Theme.Icon(9.75f), Theme.Text2, new Rectangle(inner.X, inner.Y, Theme.S(16), inner.Height));
        Draw.Text(g, _value.ToString("dd/MM/yyyy"), Theme.Body, ReadOnly ? Theme.Text2 : Theme.Text,
            new Rectangle(inner.X + Theme.S(24), inner.Y, inner.Width - Theme.S(24), inner.Height));
    }

    internal override void OnFrameClick()
    {
        Frame.Focus();
        if (ReadOnly)
            return;
        var calendar = new MonthCalendar { MaxSelectionCount = 1, ShowToday = true, Font = Theme.Body };
        calendar.SetDate(_value.ToDateTime(TimeOnly.MinValue));
        var drop = new ToolStripDropDown { Padding = Padding.Empty, DropShadowEnabled = true };
        drop.Items.Add(new ToolStripControlHost(calendar) { Padding = Padding.Empty, Margin = Padding.Empty });
        calendar.DateSelected += (_, e) =>
        {
            Value = DateOnly.FromDateTime(e.Start);
            drop.Close();
        };
        drop.Closed += (_, _) => MenuRenderer.DisposeLater(this, drop);
        drop.Show(Frame, new Point(0, Frame.Height + Theme.S(4)));
    }

    internal override void OnFrameKey(KeyEventArgs e)
    {
        if (ReadOnly)
            return;
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.F4)
            OnFrameClick();
        else if (e.KeyCode == Keys.Up)
            Value = _value.AddDays(1);
        else if (e.KeyCode == Keys.Down)
            Value = _value.AddDays(-1);
    }
}
