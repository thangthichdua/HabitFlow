using System.ComponentModel;
using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Views;

public enum CalendarMode { Day, Week, Month }

public sealed record CalendarEvent(OccurrenceRecord Record, string Icon);

/// <summary>Hạn chót của một mục tiêu hiển thị trên lịch.</summary>
public sealed record GoalDeadline(DateOnly Day, string Name, PlanStatus Status);

/// <summary>
/// Lịch cá nhân tự vẽ: Ngày / Tuần (lưới giờ, có vạch "bây giờ") và Tháng (ô ngày, tối đa vài lượt + "thêm n").
/// Màu theo danh mục, trạng thái bằng dấu ✓ / ✕ / ○; hạn chót mục tiêu hiện ở hàng "cả ngày".
/// </summary>
public sealed class CalendarView : PaintedControl
{
    private const int Gutter = 56, HourHeight = 58, HeaderHeight = 58, MonthHeader = 34;
    private readonly List<(RectangleF Box, CalendarEvent Event)> _blocks = [];
    private readonly List<(RectangleF Box, DateOnly Day)> _cells = [];
    private IReadOnlyList<CalendarEvent> _events = [];
    private IReadOnlyList<GoalDeadline> _deadlines = [];
    private CalendarEvent? _hover;
    private DateOnly? _hoverDay;
    private int _firstHour = 5, _lastHour = 23, _scroll;

    public CalendarView()
    {
        SetStyle(ControlStyles.Selectable, true);
        BackColor = Theme.Surface;
    }

    public CalendarMode Mode { get; private set; } = CalendarMode.Week;
    public DateOnly AnchorDay { get; private set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateOnly Today { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateTime Now { get; set; }

    public DateOnly? SelectedDay { get; private set; }

    public event EventHandler<DateOnly>? DaySelected;
    public event EventHandler<(CalendarEvent Event, Rectangle Bounds)>? EventClicked;

    public static DateOnly WeekStart(DateOnly day) => ReportService.PeriodStart(day, ReportPeriod.Week);

    public static (DateOnly From, DateOnly To) RangeOf(CalendarMode mode, DateOnly anchor) => mode switch
    {
        CalendarMode.Day => (anchor, anchor),
        CalendarMode.Week => (WeekStart(anchor), WeekStart(anchor).AddDays(6)),
        _ => (WeekStart(new DateOnly(anchor.Year, anchor.Month, 1)), WeekStart(new DateOnly(anchor.Year, anchor.Month, 1)).AddDays(41)),
    };

    public void Show(CalendarMode mode, DateOnly anchor, IReadOnlyList<CalendarEvent> events, IReadOnlyList<GoalDeadline> deadlines)
    {
        (Mode, AnchorDay, _events, _deadlines) = (mode, anchor, events, deadlines);
        _firstHour = Math.Min(6, events.Select(e => e.Record.Occurrence.DueAt.Hour).DefaultIfEmpty(6).Min());
        _lastHour = Math.Max(22, events.Select(e => e.Record.EndsAt.Date > e.Record.Occurrence.DueAt.Date ? 24 : e.Record.EndsAt.Hour + 1).DefaultIfEmpty(22).Max());
        var earliest = events.Count == 0 ? Math.Max(_firstHour, Now.Hour - 2) : events.Min(e => e.Record.Occurrence.DueAt.Hour);
        _scroll = Math.Clamp((earliest - _firstHour) * Theme.S(HourHeight) - Theme.S(16), 0, MaxScroll);
        var (from, to) = RangeOf(mode, anchor);
        if (SelectedDay is not { } d || d < from || d > to)
            SelectedDay = Today >= from && Today <= to ? Today : anchor;
        Invalidate();
    }

    private int AllDayHeight => _deadlines.Count > 0 ? Theme.S(30) : 0;

    private int MaxScroll => Math.Max(0, Theme.S(HeaderHeight) + AllDayHeight + (_lastHour - _firstHour) * Theme.S(HourHeight) - Height);

    private static string Mark(OccurrenceStatus status) => status switch
    {
        OccurrenceStatus.Done => Icons.Check,
        OccurrenceStatus.Missed => Icons.Close,
        _ => "",
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        _blocks.Clear();
        _cells.Clear();
        var g = e.Graphics;
        g.Clear(Theme.Surface);
        Draw.Smooth(g);
        if (Mode == CalendarMode.Month)
            PaintMonth(g);
        else
            PaintTimeline(g, Mode == CalendarMode.Day ? 1 : 7);
    }

    private void PaintTimeline(Graphics g, int days)
    {
        var start = Mode == CalendarMode.Day ? AnchorDay : WeekStart(AnchorDay);
        var gutter = Theme.S(Gutter);
        var colW = (Width - gutter) / (float)days;
        var hourH = Theme.S(HourHeight);
        var top = Theme.S(HeaderHeight) + AllDayHeight;
        using var line = new Pen(Theme.Divider);
        using var half = new Pen(Draw.Blend(Theme.Divider, Theme.Surface, 0.5f)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

        g.SetClip(new Rectangle(0, top, Width, Height - top));
        for (var h = _firstHour; h <= _lastHour; h++)
        {
            var y = top + (h - _firstHour) * hourH - _scroll;
            g.DrawLine(line, gutter, y, Width, y);
            g.DrawLine(half, gutter, y + hourH / 2f, Width, y + hourH / 2f);
            if (h < _lastHour)
                Draw.Text(g, $"{h:00}:00", Theme.Caption, Theme.Muted, new Rectangle(0, y - Theme.S(8), gutter - Theme.S(10), Theme.S(16)), Draw.Right);
        }
        for (var d = 0; d < days; d++)
        {
            var day = start.AddDays(d);
            var x = gutter + d * colW;
            if (day == Today)
                using (var tint = new SolidBrush(Draw.Alpha(Theme.Primary, 9)))
                    g.FillRectangle(tint, x, top, colW, Height);
            g.DrawLine(line, x, top, x, Height);
            PaintBlocks(g, day, x, colW, top);
        }
        if (Now.Date >= start.ToDateTime(TimeOnly.MinValue) && DateOnly.FromDateTime(Now) <= start.AddDays(days - 1))
        {
            var col = DateOnly.FromDateTime(Now).DayNumber - start.DayNumber;
            var y = top + (float)((Now - Now.Date).TotalHours - _firstHour) * hourH - _scroll;
            var x = gutter + col * colW;
            using var pen = new Pen(Theme.Danger, Theme.S(1.6f));
            g.DrawLine(pen, x, y, x + colW, y);
            using var dot = new SolidBrush(Theme.Danger);
            g.FillEllipse(dot, x - Theme.S(4), y - Theme.S(4), Theme.S(8), Theme.S(8));
        }
        g.ResetClip();

        // Tiêu đề ngày + hàng "cả ngày" (hạn chót mục tiêu)
        using (var header = new SolidBrush(Theme.Surface))
            g.FillRectangle(header, 0, 0, Width, top);
        g.DrawLine(line, 0, top, Width, top);
        for (var d = 0; d < days; d++)
        {
            var day = start.AddDays(d);
            var x = gutter + d * colW;
            var isToday = day == Today;
            var cx = days == 1 ? (int)x + Theme.S(12) : (int)(x + colW / 2);
            var flags = days == 1 ? Draw.Left : Draw.Center;
            var labelRect = days == 1 ? new Rectangle(cx, Theme.S(8), Theme.S(200), Theme.S(16)) : new Rectangle((int)x, Theme.S(8), (int)colW, Theme.S(16));
            Draw.Text(g, days == 1 ? Format.Weekday(day.DayOfWeek).ToUpperInvariant() : day.DayOfWeek.ToVietnameseShort(), Theme.Caption,
                isToday ? Theme.Primary : Theme.Muted, labelRect, flags);
            var circle = days == 1
                ? new Rectangle(cx, Theme.S(24), Theme.S(28), Theme.S(28))
                : new Rectangle(cx - Theme.S(14), Theme.S(24), Theme.S(28), Theme.S(28));
            if (isToday)
                using (var brush = new SolidBrush(Theme.Primary))
                    g.FillEllipse(brush, circle);
            Draw.Text(g, day.Day.ToString(), Theme.Title, isToday ? Color.White : Theme.Text, circle, Draw.Center);
            foreach (var deadline in _deadlines.Where(dl => dl.Day == day))
            {
                var chip = new RectangleF(x + Theme.S(4), Theme.S(HeaderHeight) + Theme.S(3), colW - Theme.S(8), Theme.S(24));
                Draw.Fill(g, chip, Theme.S(6), Theme.WarningSoft);
                Draw.Glyph(g, Icons.Flag, Theme.Icon(8.25f), Theme.Warning, new Rectangle((int)chip.X + Theme.S(4), (int)chip.Y, Theme.S(16), (int)chip.Height));
                Draw.Text(g, $"Hạn: {deadline.Name}", Theme.SmallStrong, Theme.Warning,
                    Rectangle.Round(new RectangleF(chip.X + Theme.S(22), chip.Y, chip.Width - Theme.S(24), chip.Height)));
            }
        }
        if (AllDayHeight > 0)
            Draw.Text(g, "Cả ngày", Theme.Caption, Theme.Muted, new Rectangle(0, Theme.S(HeaderHeight), gutter - Theme.S(10), AllDayHeight), Draw.Right);
        g.DrawLine(line, 0, Theme.S(HeaderHeight) - 1, Width, Theme.S(HeaderHeight) - 1);
    }

    private void PaintBlocks(Graphics g, DateOnly day, float x, float width, int top)
    {
        var items = _events.Where(e => e.Record.Occurrence.DueDate == day).OrderBy(e => e.Record.Occurrence.DueAt).ToList();
        var lanes = new List<DateTime>();
        var laneOf = new Dictionary<CalendarEvent, int>();
        foreach (var item in items)
        {
            var lane = lanes.FindIndex(end => end <= item.Record.Occurrence.DueAt);
            if (lane < 0) { lanes.Add(item.Record.EndsAt); lane = lanes.Count - 1; }
            else lanes[lane] = item.Record.EndsAt;
            laneOf[item] = lane;
        }
        var laneW = (width - Theme.S(8)) / Math.Max(1, lanes.Count);
        var hourH = Theme.S(HourHeight);
        foreach (var item in items)
        {
            var o = item.Record.Occurrence;
            var y = top + (float)((o.DueAt - o.DueAt.Date).TotalHours - _firstHour) * hourH - _scroll;
            var h = Math.Max(Theme.S(46), (float)(item.Record.EndsAt - o.DueAt).TotalHours * hourH - Theme.S(2));
            var box = new RectangleF(x + Theme.S(4) + laneOf[item] * laneW, y + 1, laneW - Theme.S(3), h);
            var color = Theme.ColorOf(item.Record.CategoryColor);
            var back = o.Status switch
            {
                OccurrenceStatus.Missed => Theme.DangerSoft,
                OccurrenceStatus.Done => Draw.Tint(color, 0.80),
                _ => Draw.Tint(color, 0.91),
            };
            Draw.Fill(g, box, Theme.S(8), back);
            if (item == _hover)
                Draw.Stroke(g, box, Theme.S(8), color, 1.5f);
            Draw.Fill(g, new RectangleF(box.X, box.Y, Theme.S(4), box.Height), Theme.S(2), o.Status == OccurrenceStatus.Missed ? Theme.Danger : color);
            var textX = (int)box.X + Theme.S(10);
            var textW = (int)box.Width - Theme.S(14);
            var fore = Draw.Shade(color, -0.45);
            Draw.Glyph(g, HabitIcons.Emoji(item.Icon), Theme.Emoji(8.25f), fore, new Rectangle(textX - Theme.S(2), (int)box.Y + Theme.S(4), Theme.S(16), Theme.S(18)));
            var mark = Mark(o.Status);
            Draw.Text(g, item.Record.HabitName, Theme.SmallStrong, fore,
                new Rectangle(textX + Theme.S(16), (int)box.Y + Theme.S(4), textW - Theme.S(16) - (mark.Length > 0 ? Theme.S(16) : 0), Theme.S(18)));
            if (mark.Length > 0)
                Draw.Glyph(g, mark, Theme.Icon(7.5f), o.Status == OccurrenceStatus.Done ? Theme.Success : Theme.Danger,
                    new Rectangle((int)box.Right - Theme.S(20), (int)box.Y + Theme.S(4), Theme.S(16), Theme.S(18)));
            var detail = o.Status == OccurrenceStatus.Done
                ? $"{o.DueAt:HH:mm} · {Format.Number(o.ActualValue ?? 0)}/{Format.Number(o.TargetSnapshot)} {item.Record.Unit}"
                : $"{o.DueAt:HH:mm}–{item.Record.EndsAt:HH:mm}";
            Draw.Text(g, detail, Theme.Caption, Draw.Blend(fore, back, 0.25), new Rectangle(textX, (int)box.Y + Theme.S(23), textW, Theme.S(16)));
            _blocks.Add((box, item));
        }
    }

    private void PaintMonth(Graphics g)
    {
        var (from, _) = RangeOf(CalendarMode.Month, AnchorDay);
        var cellW = Width / 7f;
        var cellH = (Height - Theme.S(MonthHeader)) / 6f;
        using var line = new Pen(Theme.Divider);
        for (var d = 0; d < 7; d++)
            Draw.Text(g, WeekdayPicker.Order[d].ToVietnameseShort(), Theme.SmallStrong, Theme.Muted,
                new Rectangle((int)(d * cellW), 0, (int)cellW, Theme.S(MonthHeader)), Draw.Center);
        for (var i = 0; i < 42; i++)
        {
            var day = from.AddDays(i);
            var box = new RectangleF(i % 7 * cellW, Theme.S(MonthHeader) + i / 7 * cellH, cellW, cellH);
            _cells.Add((box, day));
            var inMonth = day.Month == AnchorDay.Month;
            if (!inMonth)
                using (var outside = new SolidBrush(Theme.SurfaceAlt))
                    g.FillRectangle(outside, box);
            else if (_hoverDay == day)
                using (var hover = new SolidBrush(Draw.Blend(Theme.SurfaceAlt, Theme.Surface, 0.4f)))
                    g.FillRectangle(hover, box);
            g.DrawRectangle(line, box.X, box.Y, box.Width, box.Height);
            if (day == SelectedDay)
                Draw.Stroke(g, RectangleF.Inflate(box, -2, -2), Theme.S(6), Theme.Primary, 1.6f);

            var num = new Rectangle((int)box.X + Theme.S(8), (int)box.Y + Theme.S(6), Theme.S(26), Theme.S(24));
            if (day == Today)
                using (var brush = new SolidBrush(Theme.Primary))
                    g.FillEllipse(brush, num);
            Draw.Text(g, day.Day.ToString(), day == Today ? Theme.SmallStrong : Theme.Small,
                day == Today ? Color.White : inMonth ? Theme.Text : Theme.Muted, num, Draw.Center);

            var y = num.Bottom + Theme.S(4);
            var lineH = Theme.S(21);
            var capacity = Math.Max(0, (int)((box.Bottom - y - Theme.S(4)) / lineH));
            foreach (var deadline in _deadlines.Where(dl => dl.Day == day).Take(capacity))
            {
                var chip = new RectangleF(box.X + Theme.S(5), y, box.Width - Theme.S(10), lineH - Theme.S(3));
                Draw.Fill(g, chip, Theme.S(5), Theme.WarningSoft);
                Draw.Text(g, $"⚑ {deadline.Name}", Theme.Caption, Theme.Warning, Rectangle.Round(new RectangleF(chip.X + Theme.S(5), chip.Y, chip.Width - Theme.S(8), chip.Height)));
                y += lineH;
                capacity--;
            }
            var items = _events.Where(e => e.Record.Occurrence.DueDate == day).OrderBy(e => e.Record.Occurrence.DueAt).ToList();
            var shown = items.Count > capacity ? Math.Max(0, capacity - 1) : items.Count;
            for (var k = 0; k < shown; k++)
            {
                var item = items[k];
                var o = item.Record.Occurrence;
                var color = Theme.ColorOf(item.Record.CategoryColor);
                var chip = new RectangleF(box.X + Theme.S(5), y, box.Width - Theme.S(10), lineH - Theme.S(3));
                if (item == _hover)
                    Draw.Fill(g, chip, Theme.S(5), Draw.Tint(color, 0.88));
                using (var dot = new SolidBrush(o.Status == OccurrenceStatus.Missed ? Theme.Danger : color))
                    g.FillEllipse(dot, chip.X + Theme.S(4), chip.Y + (chip.Height - Theme.S(7)) / 2, Theme.S(7), Theme.S(7));
                var markW = o.Status == OccurrenceStatus.Pending ? 0 : Theme.S(14);
                Draw.Text(g, $"{o.DueAt:HH:mm} {item.Record.HabitName}", Theme.Caption, inMonth ? Theme.Text : Theme.Muted,
                    Rectangle.Round(new RectangleF(chip.X + Theme.S(14), chip.Y, chip.Width - Theme.S(16) - markW, chip.Height)));
                if (markW > 0)
                    Draw.Glyph(g, Mark(o.Status), Theme.Icon(6.75f), o.Status == OccurrenceStatus.Done ? Theme.Success : Theme.Danger,
                        Rectangle.Round(new RectangleF(chip.Right - markW, chip.Y, markW, chip.Height)));
                _blocks.Add((chip, item));
                y += lineH;
            }
            if (items.Count > shown)
                Draw.Text(g, $"+{items.Count - shown} lượt khác", Theme.Caption, Theme.Primary,
                    new Rectangle((int)box.X + Theme.S(10), y, (int)box.Width - Theme.S(14), lineH - Theme.S(3)));
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Mode == CalendarMode.Month)
            return;
        _scroll = Math.Clamp(_scroll - e.Delta / 2, 0, MaxScroll);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Focus(); // để con lăn chuột cuộn lưới giờ
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = _blocks.LastOrDefault(b => b.Box.Contains(e.Location)).Event;
        DateOnly? day = Mode == CalendarMode.Month ? _cells.FirstOrDefault(c => c.Box.Contains(e.Location)) is { Box.Width: > 0 } cell ? cell.Day : null : null;
        if (hit == _hover && day == _hoverDay)
            return;
        (_hover, _hoverDay) = (hit, day);
        Cursor = hit != null || day != null ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        (_hover, _hoverDay) = (null, null);
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_hover != null)
        {
            var box = _blocks.Last(b => b.Event == _hover).Box;
            EventClicked?.Invoke(this, (_hover, Rectangle.Round(box)));
        }
        else if (_hoverDay is { } day)
        {
            SelectedDay = day;
            Invalidate();
            DaySelected?.Invoke(this, day);
        }
    }
}
