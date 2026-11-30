using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Views;

/// <summary>Ô chỉ số trên Dashboard / Thống kê: icon, nhãn, giá trị lớn, chú thích (có thể kèm vòng tiến độ).</summary>
public sealed class KpiTile : PaintedControl
{
    private string _label = "", _value = "", _caption = "";
    private string _glyph = Icons.Star;
    private bool _emoji;
    private Color _color = Theme.Primary;
    private float _ring = -1, _ringShown;

    public KpiTile() => Height = Theme.S(130);

    /// <summary>Khóa nhớ giá trị vòng tiến độ giữa các lần nạp lại (null = không chạy chuyển động).</summary>
    public string? MemoryKey { get; set; }

    public void Set(string label, string value, string caption, string glyph, Color color, bool emoji = false, float ring = -1)
    {
        (_label, _value, _caption, _glyph, _color, _emoji) = (label, value, caption, glyph, color, emoji);
        _ring = ring;
        if (ring >= 0)
            Animator.Value(this, MemoryKey, ring, v => { _ringShown = v; Invalidate(); });
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var box = new RectangleF(Card.Inset.Left, Card.Inset.Top, Width - Card.Inset.Horizontal, Height - Card.Inset.Vertical);
        Draw.Shadow(g, box, Theme.S(Theme.RadiusCard));
        Draw.Fill(g, box, Theme.S(Theme.RadiusCard), Theme.Surface);
        Draw.Stroke(g, box, Theme.S(Theme.RadiusCard), Hovered ? Theme.BorderStrong : Theme.Border);
        var pad = Theme.S(18);
        var x = (int)box.X + pad;
        var bubble = new Rectangle(x, (int)box.Y + pad, Theme.S(34), Theme.S(34));
        Draw.Fill(g, bubble, Theme.S(10), Draw.Tint(_color, 0.86));
        Draw.Glyph(g, _glyph, _emoji ? Theme.Emoji(11.25f) : Theme.Icon(11.25f), _color, bubble);
        Draw.Text(g, _label, Theme.SmallStrong, Theme.Text2, new Rectangle(bubble.Right + Theme.S(10), bubble.Y, Width - bubble.Right - pad, bubble.Height));
        var right = (int)box.Right - pad;
        if (_ring >= 0)
        {
            var s = Theme.S(50);
            var ring = new RectangleF(right - s, box.Y + (box.Height - s) / 2, s, s);
            var thick = Theme.S(6f);
            var r = RectangleF.Inflate(ring, -thick / 2, -thick / 2);
            using (var track = new Pen(Theme.Hover, thick))
                g.DrawEllipse(track, r);
            if (_ringShown > 0.002f)
                using (var pen = new Pen(_color, thick) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    g.DrawArc(pen, r, -90, 360 * _ringShown);
            right -= s + Theme.S(8);
        }
        Draw.Text(g, _value, Theme.Kpi, Theme.Text, new Rectangle(x, bubble.Bottom + Theme.S(4), right - x, Theme.S(36)));
        Draw.Text(g, _caption, Theme.Small, Theme.Muted, new Rectangle(x, bubble.Bottom + Theme.S(38), right - x, Theme.S(18)));
    }
}

/// <summary>Một lượt cần làm hôm nay (hoặc ghi bù), kèm icon và streak của thói quen.</summary>
public sealed record TodayItem(OccurrenceRecord Record, string Icon, int Streak, bool IsCatchUp);

/// <summary>
/// Dòng thói quen hôm nay: nút tròn hoàn thành một chạm (có chuyển động), icon, tên, giờ; bên phải là
/// lượng thực tế/mục tiêu (bấm để nhập số), chuỗi ngày và điểm thưởng.
/// </summary>
public sealed class TodayRow : PaintedControl
{
    private Rectangle _check, _value;
    private string? _hoverPart;
    private float _fill;

    public TodayRow(TodayItem item)
    {
        Item = item;
        Height = Theme.S(58);
        _fill = item.Record.Occurrence.Status == OccurrenceStatus.Done ? 1 : 0;
        AccessibleName = item.Record.HabitName;
    }

    public TodayItem Item { get; }

    public event EventHandler? ToggleClicked;
    public event EventHandler<Rectangle>? ValueClicked;

    private bool Done => Item.Record.Occurrence.Status == OccurrenceStatus.Done;

    /// <summary>Chạy hiệu ứng đánh dấu trước khi dữ liệu được nạp lại.</summary>
    public void AnimateTo(bool done) =>
        Animator.Run(this, "check", 320, t => { _fill = (float)(done ? t : 1 - t); Invalidate(); });

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var o = Item.Record.Occurrence;
        var color = Theme.ColorOf(Item.Record.CategoryColor);
        if (Hovered)
            Draw.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(10), Theme.SurfaceAlt);

        // Nút hoàn thành
        var s = Theme.S(28);
        _check = new Rectangle(Theme.S(10), (Height - s) / 2, s, s);
        var hoverCheck = _hoverPart == "check";
        using (var ring = new Pen(_fill > 0.5f ? Theme.Success : hoverCheck ? Theme.Success : Theme.BorderStrong, Theme.S(2f)))
            g.DrawEllipse(ring, RectangleF.Inflate(_check, -1, -1));
        if (_fill > 0)
        {
            var grow = RectangleF.Inflate(_check, -s / 2f * (1 - _fill), -s / 2f * (1 - _fill));
            using var fill = new SolidBrush(Theme.Success);
            g.FillEllipse(fill, grow);
        }
        if (_fill > 0.4f || hoverCheck)
            Draw.Glyph(g, Icons.Check, Theme.Icon(9f), _fill > 0.4f ? Color.White : Theme.Success, _check);

        // Icon thói quen
        var bubble = new Rectangle(_check.Right + Theme.S(14), (Height - Theme.S(40)) / 2, Theme.S(40), Theme.S(40));
        Draw.Fill(g, bubble, Theme.S(12), Draw.Tint(color, 0.86));
        Draw.Glyph(g, HabitIcons.Emoji(Item.Icon), Theme.Emoji(12f), color, bubble);

        // Bên phải: thực tế/mục tiêu, streak, thưởng (khung hẹp: bỏ streak, bỏ đơn vị)
        var compact = Width < Theme.S(420);
        var right = Width - Theme.S(12);
        if (o.BonusPoints > 0)
        {
            var w = Draw.Pill(g, $"+{o.BonusPoints}", Theme.SmallStrong, Theme.Gold, Draw.Tint(Theme.Gold, 0.85), right - Theme.S(52), (Height - Theme.S(24)) / 2, Theme.S(24), Icons.Star);
            right -= w + Theme.S(8);
        }
        if (Item.Streak > 0 && !compact)
        {
            var text = $"{Item.Streak}";
            var w = Draw.Measure(text, Theme.SmallStrong).Width + Theme.S(20);
            var r = new Rectangle(right - w, 0, w, Height);
            Draw.Glyph(g, "🔥", Theme.Emoji(9.75f), Theme.Flame, new Rectangle(r.X, 0, Theme.S(18), Height));
            Draw.Text(g, text, Theme.SmallStrong, Theme.Flame, new Rectangle(r.X + Theme.S(16), 0, w - Theme.S(16), Height));
            right -= w + Theme.S(10);
        }
        var actual = o.ActualValue is { } a ? Format.Number(a) : "0";
        var valueText = compact ? $"{actual}/{Format.Number(o.TargetSnapshot)}" : $"{actual} / {Format.Number(o.TargetSnapshot)} {Item.Record.Unit}";
        var vw = Draw.Measure(valueText, Theme.SmallStrong).Width + Theme.S(14);
        _value = new Rectangle(right - vw, (Height - Theme.S(30)) / 2, vw, Theme.S(30));
        Draw.Fill(g, _value, Theme.S(8), _hoverPart == "value" ? Theme.Hover : Theme.SurfaceAlt);
        Draw.Stroke(g, _value, Theme.S(8), _hoverPart == "value" ? Theme.BorderStrong : Theme.Border);
        Draw.Text(g, valueText, Theme.SmallStrong, Done ? Theme.Success : Theme.Text2, _value, Draw.Center);
        right = _value.X - Theme.S(12);

        // Tên và mô tả lịch
        var textX = bubble.Right + Theme.S(14);
        Draw.Text(g, Item.Record.HabitName, Theme.BodyStrong, Done ? Theme.Text2 : Theme.Text, new Rectangle(textX, Height / 2 - Theme.S(20), right - textX, Theme.S(22)));
        var meta = Item.IsCatchUp
            ? $"Ghi bù · {o.DueAt:dd/MM HH:mm} · không tính thưởng"
            : compact ? $"{o.DueAt:HH:mm}–{Item.Record.EndsAt:HH:mm}" : $"{o.DueAt:HH:mm}–{Item.Record.EndsAt:HH:mm} · {Item.Record.CategoryName} · {Item.Record.PlanName}";
        Draw.Text(g, meta, Theme.Small, Item.IsCatchUp ? Theme.Warning : Theme.Muted, new Rectangle(textX, Height / 2 + Theme.S(1), right - textX, Theme.S(20)));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var part = RectangleF.Inflate(_check, Theme.S(6), Theme.S(6)).Contains(e.Location) ? "check" : _value.Contains(e.Location) ? "value" : null;
        if (part == _hoverPart)
            return;
        _hoverPart = part;
        Cursor = part is null ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverPart = null; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverPart == "check")
            ToggleClicked?.Invoke(this, EventArgs.Empty);
        else if (_hoverPart == "value")
            ValueClicked?.Invoke(this, _value);
    }
}

/// <summary>Thẻ thói quen trên trang Thói quen.</summary>
public sealed class HabitCard : PaintedControl
{
    private Rectangle _menu, _check;
    private string? _hoverPart;
    private readonly AppButton? _progress;

    public HabitCard(HabitBoardItem item)
    {
        Item = item;
        EditableToday = item.Today.Where(r => r.PlanStatus is PlanStatus.Active or PlanStatus.Completed
            && r.Occurrence.Status != OccurrenceStatus.Missed).ToArray();
        Height = Theme.S(EditableToday.Count == 0 ? 196 : 236);
        Cursor = Cursors.Hand;
        AccessibleName = item.Habit.Name;
        if (EditableToday.Count > 0)
        {
            var detail = EditableToday.Count == 1 ? ProgressText(EditableToday[0]) : $"{EditableToday.Count} lượt hôm nay";
            _progress = new AppButton($"Ghi tiến độ · {detail}", ButtonKind.Soft, Icons.Edit, compact: true)
            {
                AutoSize = false, AccessibleName = $"Ghi tiến độ {item.Habit.Name}, {detail}",
            };
            _progress.Click += (_, _) => ProgressClicked?.Invoke(this, _progress.Bounds);
            Controls.Add(_progress);
        }
    }

    public HabitBoardItem Item { get; }
    public IReadOnlyList<OccurrenceRecord> EditableToday { get; }
    public static string ProgressText(OccurrenceRecord r) =>
        $"{Format.Number(r.Occurrence.ActualValue ?? 0)}/{Format.Number(r.Occurrence.TargetSnapshot)} {r.Unit}";
    public event EventHandler<Rectangle>? ProgressClicked;

    public event EventHandler? Open;
    public event EventHandler<Point>? MenuClicked;
    public event EventHandler? ToggleClicked;

    /// <summary>Lượt hôm nay mà nút một chạm sẽ tác động: lượt chưa đạt đầu tiên, hoặc lượt cuối nếu đã đạt hết.</summary>
    public OccurrenceRecord? TodayTarget =>
        EditableToday.FirstOrDefault(r => r.Occurrence.Status != OccurrenceStatus.Done && r.PlanStatus == PlanStatus.Active)
        ?? EditableToday.LastOrDefault();

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_progress != null)
        {
            var pad = Theme.S(18);
            _progress.SetBounds(Card.Inset.Left + pad, Height - Card.Inset.Bottom - pad - Theme.S(74),
                Math.Max(0, Width - Card.Inset.Horizontal - pad * 2), Theme.S(30));
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var habit = Item.Habit;
        var color = Theme.ColorOf(Item.Category.Color);
        var box = new RectangleF(Card.Inset.Left, Card.Inset.Top, Width - Card.Inset.Horizontal, Height - Card.Inset.Vertical);
        Draw.Shadow(g, box, Theme.S(Theme.RadiusCard), Hovered ? 2 : 1);
        Draw.Fill(g, box, Theme.S(Theme.RadiusCard), Theme.Surface);
        Draw.Stroke(g, box, Theme.S(Theme.RadiusCard), Hovered ? Theme.BorderStrong : Theme.Border);
        var pad = Theme.S(18);
        var left = (int)box.X + pad;
        var inner = (int)box.Width - pad * 2;
        var top = (int)box.Y + pad;
        var muted = habit.IsArchived;

        var bubble = new Rectangle(left, top, Theme.S(44), Theme.S(44));
        Draw.Fill(g, bubble, Theme.S(13), Draw.Tint(muted ? Theme.Muted : color, 0.86));
        Draw.Glyph(g, HabitIcons.Emoji(habit.Icon), Theme.Emoji(13.5f), muted ? Theme.Muted : color, bubble);

        _menu = new Rectangle((int)box.Right - pad - Theme.S(28) + Theme.S(6), top - Theme.S(4), Theme.S(28), Theme.S(28));
        if (_hoverPart == "menu")
            Draw.Fill(g, _menu, Theme.S(8), Theme.Hover);
        Draw.Glyph(g, Icons.More, Theme.Icon(10f), Theme.Text2, _menu);

        var textX = bubble.Right + Theme.S(12);
        var textW = _menu.X - textX - Theme.S(4);
        Draw.Text(g, habit.Name, Theme.Title, muted ? Theme.Text2 : Theme.Text, new Rectangle(textX, top + Theme.S(1), textW, Theme.S(24)));
        using (var dot = new SolidBrush(color))
            g.FillEllipse(dot, textX, top + Theme.S(29), Theme.S(7), Theme.S(7));
        Draw.Text(g, muted ? $"{Item.Category.Name} · Đã lưu trữ" : Item.Category.Name, Theme.Small, Theme.Text2,
            new Rectangle(textX + Theme.S(12), top + Theme.S(24), textW - Theme.S(12), Theme.S(18)));

        var y = bubble.Bottom + Theme.S(12);
        Draw.Text(g, habit.Description ?? "Chưa có mô tả", Theme.Small, habit.Description is null ? Theme.Muted : Theme.Text2,
            new Rectangle(left, y, inner, Theme.S(18)));
        y += Theme.S(26);

        var px = left;
        if (Item.Schedules.Count == 0)
            Draw.Pill(g, "Chưa có lịch", Theme.SmallStrong, Theme.Warning, Theme.WarningSoft, px, y, Theme.S(24), Icons.Clock);
        else
        {
            var first = Item.Schedules[0];
            px += Draw.Pill(g, $"{first.Frequency} · {first.StartTime:HH:mm}", Theme.SmallStrong, Theme.Text2, Theme.Hover, px, y, Theme.S(24), Icons.Clock) + Theme.S(6);
            if (first.ReminderMinutesBefore is { } remind)
                px += Draw.Pill(g, $"{remind}′", Theme.SmallStrong, Theme.Text2, Theme.Hover, px, y, Theme.S(24), Icons.Bell) + Theme.S(6);
            if (Item.Schedules.Count > 1)
                Draw.Pill(g, $"+{Item.Schedules.Count - 1} lịch", Theme.SmallStrong, Theme.OnPrimarySoft, Theme.PrimarySoft, px, y, Theme.S(24));
        }

        // Đáy thẻ: tiến độ tuần, chuỗi ngày, nút hoàn thành hôm nay
        var bottom = (int)box.Bottom - pad;
        var target = TodayTarget;
        var checkSize = Theme.S(36);
        _check = target is null || muted ? Rectangle.Empty : new Rectangle((int)box.Right - pad - checkSize, bottom - checkSize, checkSize, checkSize);
        if (!_check.IsEmpty)
        {
            var done = target!.Occurrence.Status == OccurrenceStatus.Done;
            using (var brush = new SolidBrush(done ? Theme.Success : _hoverPart == "check" ? Theme.SuccessSoft : Theme.Surface))
                g.FillEllipse(brush, _check);
            if (!done)
                using (var pen = new Pen(_hoverPart == "check" ? Theme.Success : Theme.BorderStrong, Theme.S(2f)))
                    g.DrawEllipse(pen, RectangleF.Inflate(_check, -1, -1));
            Draw.Glyph(g, Icons.Check, Theme.Icon(10.5f), done ? Color.White : _hoverPart == "check" ? Theme.Success : Theme.Muted, _check);
        }
        var barRight = _check.IsEmpty ? left + inner : _check.X - Theme.S(16);
        var week = Item.Week;
        Draw.Text(g, "Tuần này", Theme.Caption, Theme.Muted, new Rectangle(left, bottom - Theme.S(36), Theme.S(80), Theme.S(16)));
        var weekText = week.Due == 0 ? "—" : $"{week.Done}/{week.Due}";
        Draw.Text(g, weekText, Theme.SmallStrong, Theme.Text2, new Rectangle(left, bottom - Theme.S(36), barRight - left, Theme.S(16)), Draw.Right);
        ProgressLine.PaintBar(g, new RectangleF(left, bottom - Theme.S(16), barRight - left, Theme.S(6)),
            week.Due == 0 ? 0 : (float)week.Done / week.Due, muted ? Theme.Muted : color);
        if (Item.Streak.Current > 0)
        {
            var text = $"{Item.Streak.Current} liên tiếp";
            var w = Draw.Measure(text, Theme.SmallStrong).Width;
            var sx = left + Theme.S(70);
            Draw.Glyph(g, "🔥", Theme.Emoji(9f), Theme.Flame, new Rectangle(sx, bottom - Theme.S(37), Theme.S(16), Theme.S(18)));
            Draw.Text(g, text, Theme.SmallStrong, Theme.Flame, new Rectangle(sx + Theme.S(16), bottom - Theme.S(36), w, Theme.S(16)));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var part = _menu.Contains(e.Location) ? "menu" : !_check.IsEmpty && RectangleF.Inflate(_check, 3, 3).Contains(e.Location) ? "check" : null;
        if (part != _hoverPart) { _hoverPart = part; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverPart = null; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Right || _hoverPart == "menu")
            MenuClicked?.Invoke(this, _hoverPart == "menu" ? new Point(_menu.Left, _menu.Bottom) : e.Location);
        else if (_hoverPart == "check")
            ToggleClicked?.Invoke(this, EventArgs.Empty);
        else
            Open?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Thẻ mục tiêu: trạng thái, ưu tiên, kỳ hạn, tiến độ lớn, các thói quen liên kết.</summary>
public sealed class GoalCard : PaintedControl
{
    private Rectangle _menu;
    private bool _hoverMenu;

    public GoalCard(GoalProgress goal, IReadOnlyDictionary<int, (string Icon, Color Color)> habits, DateOnly today)
    {
        Goal = goal;
        Habits = habits;
        Today = today;
        Height = Theme.S(262);
        Cursor = Cursors.Hand;
        AccessibleName = goal.Plan.Name;
    }

    public GoalProgress Goal { get; }
    private IReadOnlyDictionary<int, (string Icon, Color Color)> Habits { get; }
    private DateOnly Today { get; }

    public event EventHandler? Open;
    public event EventHandler<Point>? MenuClicked;

    public static (Color Fore, Color Back) StatusColors(PlanStatus status) => status switch
    {
        PlanStatus.Active => (Theme.Success, Theme.SuccessSoft),
        PlanStatus.Completed => (Theme.OnPrimarySoft, Theme.PrimarySoft),
        PlanStatus.Cancelled => (Theme.Danger, Theme.DangerSoft),
        _ => (Theme.Text2, Theme.Hover),
    };

    public static (Color Fore, Color Back) PriorityColors(PlanPriority priority) => priority switch
    {
        PlanPriority.High => (Theme.Danger, Theme.DangerSoft),
        PlanPriority.Low => (Theme.Text2, Theme.Hover),
        _ => (Theme.Warning, Theme.WarningSoft),
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var plan = Goal.Plan;
        var box = new RectangleF(Card.Inset.Left, Card.Inset.Top, Width - Card.Inset.Horizontal, Height - Card.Inset.Vertical);
        Draw.Shadow(g, box, Theme.S(Theme.RadiusCard), Hovered ? 2 : 1);
        Draw.Fill(g, box, Theme.S(Theme.RadiusCard), Theme.Surface);
        Draw.Stroke(g, box, Theme.S(Theme.RadiusCard), Hovered ? Theme.BorderStrong : Theme.Border);
        var pad = Theme.S(20);
        var left = (int)box.X + pad;
        var inner = (int)box.Width - pad * 2;
        var y = (int)box.Y + pad;

        var pillH = Theme.S(24);
        var (sf, sb) = StatusColors(plan.Status);
        var x = left + Draw.Pill(g, plan.Status.ToVietnamese(), Theme.SmallStrong, sf, sb, left, y, pillH) + Theme.S(6);
        var (pf, pb) = PriorityColors(plan.Priority);
        x += Draw.Pill(g, $"Ưu tiên {plan.Priority.ToVietnamese().ToLowerInvariant()}", Theme.SmallStrong, pf, pb, x, y, pillH, Icons.Flag) + Theme.S(6);
        var days = plan.EndDate.DayNumber - plan.StartDate.DayNumber + 1;
        Draw.Pill(g, days <= 90 ? "Ngắn hạn" : "Dài hạn", Theme.SmallStrong, Theme.Text2, Theme.Hover, x, y, pillH);
        _menu = new Rectangle((int)box.Right - pad - Theme.S(24), y - Theme.S(2), Theme.S(28), Theme.S(28));
        if (_hoverMenu)
            Draw.Fill(g, _menu, Theme.S(8), Theme.Hover);
        Draw.Glyph(g, Icons.More, Theme.Icon(10f), Theme.Text2, _menu);

        y += pillH + Theme.S(14);
        Draw.Text(g, plan.Name, Theme.H2, Theme.Text, new Rectangle(left, y, inner, Theme.S(26)));
        y += Theme.S(28);
        Draw.Text(g, plan.Note ?? "Chưa có mô tả", Theme.Small, plan.Note is null ? Theme.Muted : Theme.Text2, new Rectangle(left, y, inner, Theme.S(36)), Draw.Wrap);
        y += Theme.S(40);
        Draw.Glyph(g, Icons.Calendar, Theme.Icon(8.25f), Theme.Muted, new Rectangle(left, y, Theme.S(14), Theme.S(18)));
        var deadline = plan.Status is PlanStatus.Active or PlanStatus.Draft ? " · " + Format.Deadline(plan.StartDate, plan.EndDate, Today) : "";
        Draw.Text(g, $"{plan.StartDate:dd/MM} – {plan.EndDate:dd/MM/yyyy}{deadline}", Theme.Small, Theme.Text2,
            new Rectangle(left + Theme.S(20), y, inner - Theme.S(20), Theme.S(18)));

        y += Theme.S(30);
        Draw.Text(g, Goal.Total == 0 ? "Chưa sinh lịch" : $"{Goal.Stats.Done}/{Goal.Total} lượt", Theme.Small, Theme.Text2, new Rectangle(left, y, inner, Theme.S(18)));
        Draw.Text(g, Format.Percent(Goal.Percent), Theme.BodyStrong, Theme.Text, new Rectangle(left, y - Theme.S(1), inner, Theme.S(20)), Draw.Right);
        var color = plan.Status switch
        {
            PlanStatus.Completed => Theme.Success,
            PlanStatus.Cancelled => Theme.Muted,
            _ => Theme.Primary,
        };
        ProgressLine.PaintBar(g, new RectangleF(left, y + Theme.S(24), inner, Theme.S(8)), (float)(Goal.Percent / 100m), color);

        // Đáy: các thói quen liên kết + tỷ lệ
        var by = (int)box.Bottom - pad - Theme.S(28);
        var s = Theme.S(28);
        var shown = plan.Habits.Take(4).ToList();
        for (var i = 0; i < shown.Count; i++)
        {
            var (icon, c) = Habits.TryGetValue(shown[i].HabitId, out var v) ? v : ("star", Theme.Primary);
            var circle = new Rectangle(left + i * (s - Theme.S(6)), by, s, s);
            using (var white = new SolidBrush(Theme.Surface))
                g.FillEllipse(white, RectangleF.Inflate(circle, 2, 2));
            using (var brush = new SolidBrush(Draw.Tint(c, 0.84)))
                g.FillEllipse(brush, circle);
            Draw.Glyph(g, HabitIcons.Emoji(icon), Theme.Emoji(8.25f), c, circle);
        }
        var label = plan.Habits.Count == 0 ? "Chưa có thói quen" : $"{plan.Habits.Count} thói quen";
        var lx = left + Math.Max(0, shown.Count * (s - Theme.S(6)) + Theme.S(12));
        Draw.Text(g, label, Theme.Small, Theme.Text2, new Rectangle(lx, by, Theme.S(140), s));
        var stats = Goal.Stats.Due == 0 ? "" : $"Tỷ lệ {Goal.Stats.RateText}" + (Goal.Stats.BonusPoints > 0 ? $"  ·  ★ {Goal.Stats.BonusPoints}" : "");
        Draw.Text(g, stats, Theme.SmallStrong, Theme.Text2, new Rectangle(left, by, inner, s), Draw.Right);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hover = _menu.Contains(e.Location);
        if (hover != _hoverMenu) { _hoverMenu = hover; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hoverMenu || e.Button == MouseButtons.Right)
            MenuClicked?.Invoke(this, _hoverMenu ? new Point(_menu.Left, _menu.Bottom) : e.Location);
        else
            Open?.Invoke(this, EventArgs.Empty);
    }
}
