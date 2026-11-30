using System.ComponentModel;
using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.GUI.Ui;

public enum ScheduleMode { Week, Month }

/// <summary>
/// Lịch biểu dạng thời khóa biểu (F4.4): tuần = cột ngày × hàng giờ, tháng = lưới 6 × 7 ngày.
/// Tự vẽ bằng GDI+; dữ liệu là các OccurrenceRecord đã lọc sẵn từ ReportService.
/// </summary>
public sealed class ScheduleView : Control
{
    private const int HeaderHeight = 44;
    private const int TimeColumn = 56;
    private const int HourHeight = 60;
    private readonly ToolTip _tip = new() { InitialDelay = 300, ReshowDelay = 100 };
    private readonly List<(RectangleF Box, OccurrenceRecord Record)> _blocks = [];
    private readonly List<(RectangleF Box, DateOnly Day)> _cells = [];
    private IReadOnlyList<OccurrenceRecord> _records = [];
    private OccurrenceRecord? _hover;
    private int _firstHour = 5, _lastHour = 22, _scroll;

    public ScheduleView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Surface;
        Font = Theme.Small;
    }

    public ScheduleMode Mode { get; private set; }
    public DateOnly AnchorDay { get; private set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateOnly Today { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateTime Now { get; set; }
    public DateOnly? SelectedDay { get; private set; }

    public event EventHandler<DateOnly>? DaySelected;
    public event EventHandler<OccurrenceRecord>? OccurrenceActivated;

    /// <summary>Khoảng ngày cần nạp dữ liệu cho chế độ và mốc hiện tại.</summary>
    public (DateOnly From, DateOnly To) Range => Mode == ScheduleMode.Week
        ? (WeekStart(AnchorDay), WeekStart(AnchorDay).AddDays(6))
        : (WeekStart(new DateOnly(AnchorDay.Year, AnchorDay.Month, 1)), WeekStart(new DateOnly(AnchorDay.Year, AnchorDay.Month, 1)).AddDays(41));

    public static DateOnly WeekStart(DateOnly day) => ReportService.PeriodStart(day, ReportPeriod.Week);

    public void Show(ScheduleMode mode, DateOnly anchor, IReadOnlyList<OccurrenceRecord> records)
    {
        Mode = mode;
        AnchorDay = anchor;
        _records = records;
        if (records.Count > 0)
        {
            _firstHour = Math.Min(5, records.Min(r => r.Occurrence.DueAt.Hour));
            _lastHour = Math.Max(22, records.Max(r => r.EndsAt.Date > r.Occurrence.DueAt.Date ? 24 : r.EndsAt.Hour + (r.EndsAt.Minute > 0 ? 1 : 0)));
        }
        // Cuộn tới lượt sớm nhất để không phải kéo qua các giờ trống.
        var earliest = records.Count == 0 ? _firstHour : records.Min(r => r.Occurrence.DueAt.Hour);
        _scroll = Math.Clamp((earliest - _firstHour) * HourHeight, 0, MaxScroll);
        var (from, to) = Range;
        if (SelectedDay is not { } selected || selected < from || selected > to)
            SelectedDay = Today >= from && Today <= to ? Today : anchor;
        Invalidate();
    }

    public void Select(DateOnly day)
    {
        SelectedDay = day;
        Invalidate();
        DaySelected?.Invoke(this, day);
    }

    private static string Symbol(OccurrenceStatus status) => status switch
    {
        OccurrenceStatus.Done => "✔",
        OccurrenceStatus.Missed => "✘",
        _ => "◷",
    };

    private static string StateText(OccurrenceRecord r)
    {
        var o = r.Occurrence;
        return o.Status switch
        {
            OccurrenceStatus.Done => $"✔ {Theme.Number(o.ActualValue ?? 0)}/{Theme.Number(o.TargetSnapshot)} {r.Unit}" + (o.BonusPoints > 0 ? " ★" : ""),
            OccurrenceStatus.Missed => "✘ Bỏ lỡ",
            _ => "◷ Chờ",
        };
    }

    private static Color Tint(Color color, float amount) => Color.FromArgb(
        (int)(color.R + (255 - color.R) * amount), (int)(color.G + (255 - color.G) * amount), (int)(color.B + (255 - color.B) * amount));

    protected override void OnPaint(PaintEventArgs e)
    {
        _blocks.Clear();
        _cells.Clear();
        e.Graphics.Clear(BackColor);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        if (Mode == ScheduleMode.Week)
            PaintWeek(e.Graphics);
        else
            PaintMonth(e.Graphics);
        using var border = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private void PaintWeek(Graphics g)
    {
        var start = WeekStart(AnchorDay);
        var dayWidth = (Width - TimeColumn - 1) / 7f;
        using var line = new Pen(Theme.Border);
        using var faint = new Pen(Theme.Track) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
        using var ink = new SolidBrush(Theme.Ink);
        using var muted = new SolidBrush(Theme.Muted);
        using var bold = new Font(Theme.Label.FontFamily, 9f, FontStyle.Bold);

        // Lưới giờ (cuộn dọc bằng con lăn chuột).
        g.SetClip(new RectangleF(0, HeaderHeight, Width, Height - HeaderHeight));
        for (var h = _firstHour; h <= _lastHour; h++)
        {
            var y = HeaderHeight + (h - _firstHour) * HourHeight - _scroll;
            g.DrawLine(line, TimeColumn, y, Width, y);
            g.DrawLine(faint, TimeColumn, y + HourHeight / 2f, Width, y + HourHeight / 2f);
            if (h < _lastHour)
                g.DrawString($"{h:00}:00", Font, muted, 6, y + 2);
        }
        for (var d = 0; d < 7; d++)
        {
            var day = start.AddDays(d);
            var x = TimeColumn + d * dayWidth;
            if (day == Today)
                using (var todayBrush = new SolidBrush(Color.FromArgb(70, Theme.PrimarySelected)))
                    g.FillRectangle(todayBrush, x, HeaderHeight, dayWidth, Height);
            g.DrawLine(line, x, 0, x, Height);
            PaintDayBlocks(g, day, x, dayWidth);
        }
        // Vạch giờ hiện tại.
        if (Today >= start && Today <= start.AddDays(6))
        {
            var y = HeaderHeight + (float)((Now - Now.Date).TotalHours - _firstHour) * HourHeight - _scroll;
            var x = TimeColumn + (Today.DayNumber - start.DayNumber) * dayWidth;
            using var nowPen = new Pen(Theme.Danger, 2);
            g.DrawLine(nowPen, x, y, x + dayWidth, y);
        }
        g.ResetClip();

        // Tiêu đề ngày.
        using var header = new SolidBrush(Theme.Panel);
        g.FillRectangle(header, 0, 0, Width, HeaderHeight);
        g.DrawLine(line, 0, HeaderHeight, Width, HeaderHeight);
        for (var d = 0; d < 7; d++)
        {
            var day = start.AddDays(d);
            var x = TimeColumn + d * dayWidth;
            var isToday = day == Today;
            if (isToday)
                using (var sel = new SolidBrush(Theme.Primary))
                    g.FillRectangle(sel, x + 1, 1, dayWidth - 1, HeaderHeight - 1);
            using var text = new SolidBrush(isToday ? Color.White : Theme.Ink);
            g.DrawString(Theme.WeekdayName(day.ToDateTime(TimeOnly.MinValue).DayOfWeek), bold, text, x + 8, 5);
            g.DrawString(day.ToString("dd.MM.yyyy"), Font, text, x + 8, 23);
            g.DrawLine(line, x, 0, x, HeaderHeight);
        }
    }

    private void PaintDayBlocks(Graphics g, DateOnly day, float x, float width)
    {
        var items = _records.Where(r => r.Occurrence.DueDate == day).OrderBy(r => r.Occurrence.DueAt).ToList();
        // Chia làn khi khung giờ chồng nhau (lịch sử của kế hoạch cũ có thể chồng kế hoạch mới).
        var lanes = new List<DateTime>();
        var laneOf = new Dictionary<OccurrenceRecord, int>();
        foreach (var item in items)
        {
            var lane = lanes.FindIndex(end => end <= item.Occurrence.DueAt);
            if (lane < 0) { lanes.Add(item.EndsAt); lane = lanes.Count - 1; }
            else lanes[lane] = item.EndsAt;
            laneOf[item] = lane;
        }
        var laneWidth = (width - 6) / Math.Max(1, lanes.Count);
        using var ink = new SolidBrush(Theme.Ink);
        using var bold = new Font(Theme.Label.FontFamily, 8.5f, FontStyle.Bold);
        foreach (var item in items)
        {
            var o = item.Occurrence;
            var top = HeaderHeight + (float)((o.DueAt - o.DueAt.Date).TotalHours - _firstHour) * HourHeight - _scroll;
            var height = Math.Max(50f, (float)(item.EndsAt - o.DueAt).TotalHours * HourHeight);
            var box = new RectangleF(x + 3 + laneOf[item] * laneWidth, top + 1, laneWidth - 3, height - 2);
            var color = Theme.ColorOf(item.CategoryColor, Theme.Primary);
            using (var fill = new SolidBrush(o.Status == OccurrenceStatus.Missed ? Tint(Theme.Danger, 0.88f) : Tint(color, 0.82f)))
                g.FillRectangle(fill, box);
            using (var bar = new SolidBrush(color))
                g.FillRectangle(bar, box.Left, box.Top, 4, box.Height);
            if (item == _hover)
                using (var hover = new Pen(Theme.Primary, 2))
                    g.DrawRectangle(hover, box.Left, box.Top, box.Width, box.Height);
            var textBox = new RectangleF(box.Left + 7, box.Top + 2, box.Width - 9, box.Height - 4);
            var lines = $"{o.DueAt:HH:mm}–{item.EndsAt:HH:mm}\n{StateText(item)}";
            g.DrawString(item.HabitName, bold, ink, textBox);
            g.DrawString(lines, Font, ink, new RectangleF(textBox.Left, textBox.Top + 15, textBox.Width, textBox.Height - 15));
            _blocks.Add((box, item));
        }
    }

    private void PaintMonth(Graphics g)
    {
        var (from, _) = Range;
        var cellWidth = (Width - 1) / 7f;
        var cellHeight = (Height - 28 - 1) / 6f;
        using var line = new Pen(Theme.Border);
        using var ink = new SolidBrush(Theme.Ink);
        using var muted = new SolidBrush(Theme.Muted);
        using var bold = new Font(Theme.Label.FontFamily, 9f, FontStyle.Bold);
        using var header = new SolidBrush(Theme.Panel);
        g.FillRectangle(header, 0, 0, Width, 28);
        for (var d = 0; d < 7; d++)
            g.DrawString(((DayOfWeek)((d + 1) % 7)).ToVietnameseShort(), bold, ink, d * cellWidth + cellWidth / 2 - 10, 6);

        for (var i = 0; i < 42; i++)
        {
            var day = from.AddDays(i);
            var box = new RectangleF(i % 7 * cellWidth, 28 + i / 7 * cellHeight, cellWidth, cellHeight);
            _cells.Add((box, day));
            var inMonth = day.Month == AnchorDay.Month;
            if (day == SelectedDay)
                using (var sel = new SolidBrush(Theme.PrimarySelected))
                    g.FillRectangle(sel, box);
            else if (!inMonth)
                using (var outside = new SolidBrush(ColorTranslator.FromHtml("#FAFBFC")))
                    g.FillRectangle(outside, box);
            g.DrawRectangle(line, box.X, box.Y, box.Width, box.Height);

            var number = day.Day.ToString();
            if (day == Today)
            {
                using var circle = new SolidBrush(Theme.Primary);
                g.FillEllipse(circle, box.Right - 28, box.Top + 4, 22, 20);
                g.DrawString(number, bold, Brushes.White, box.Right - 26 + (number.Length == 1 ? 4 : 0), box.Top + 6);
            }
            else
                g.DrawString(number, bold, inMonth ? ink : muted, box.Right - 24, box.Top + 6);

            var items = _records.Where(r => r.Occurrence.DueDate == day).OrderBy(r => r.Occurrence.DueAt).ToList();
            var capacity = Math.Max(0, (int)((cellHeight - 30) / 17));
            var shown = items.Count > capacity ? Math.Max(0, capacity - 1) : items.Count;
            for (var k = 0; k < shown; k++)
            {
                var item = items[k];
                var y = box.Top + 26 + k * 17;
                var color = Theme.ColorOf(item.CategoryColor, Theme.Primary);
                using var dot = new SolidBrush(color);
                g.FillRectangle(dot, box.Left + 6, y + 4, 4, 10);
                using var text = new SolidBrush(inMonth ? Theme.Ink : Theme.Muted);
                g.DrawString($"{item.Occurrence.DueAt:HH:mm} {item.HabitName} {Symbol(item.Occurrence.Status)}", Font, text,
                    new RectangleF(box.Left + 13, y, box.Width - 16, 16), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            }
            if (items.Count > shown)
                g.DrawString($"+{items.Count - shown} lượt", Font, muted, box.Left + 13, box.Top + 26 + shown * 17);
        }
    }

    private int MaxScroll => Math.Max(0, HeaderHeight + (_lastHour - _firstHour) * HourHeight - Height);

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Focus(); // để con lăn chuột cuộn được lưới giờ
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Mode != ScheduleMode.Week)
            return;
        _scroll = Math.Clamp(_scroll - e.Delta / 2, 0, MaxScroll);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = _blocks.LastOrDefault(b => b.Box.Contains(e.Location)).Record;
        if (hit == _hover)
            return;
        _hover = hit;
        Invalidate();
        _tip.SetToolTip(this, hit is null ? null
            : $"{hit.HabitName} • {hit.CategoryName} • Kế hoạch: {hit.PlanName}\nMục tiêu {Theme.Number(hit.Occurrence.TargetSnapshot)} {hit.Unit} • {hit.Occurrence.Status.ToVietnamese()}" +
              "\nNhấp đúp để ghi nhật ký");
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        Focus();
        if (Mode == ScheduleMode.Month && _cells.FirstOrDefault(c => c.Box.Contains(e.Location)) is { Box.Width: > 0 } cell)
            Select(cell.Day);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_blocks.LastOrDefault(b => b.Box.Contains(e.Location)).Record is { } record)
            OccurrenceActivated?.Invoke(this, record);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _tip.Dispose();
        base.Dispose(disposing);
    }
}
