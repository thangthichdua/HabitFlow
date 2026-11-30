using System.Globalization;
using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F4.2 + F4.4 – Lịch cá nhân: xem theo Ngày / Tuần / Tháng, lọc theo danh mục, hạn chót mục tiêu, màu theo trạng thái;
/// khung bên phải là chi tiết ngày đang chọn (các lượt, ghi chú nhật ký ngày đó). Bấm một lượt để xem và đánh dấu.
/// </summary>
public sealed class frm004_lich : Page
{
    private readonly Segmented _mode = new("Ngày", "Tuần", "Tháng") { SelectedIndex = 1 };
    private readonly AppButton _categoryButton = new("Tất cả danh mục", ButtonKind.Secondary, Icons.Filter);
    private DateOnly _anchor;
    private DateOnly _selected;
    private int? _categoryId;
    private IReadOnlyList<CategorySummary> _categories = [];
    private IReadOnlyList<CalendarEvent> _events = [];
    private IReadOnlyList<GoalDeadline> _deadlines = [];

    public frm004_lich(AppServices services, frmMain shell) : base(services, shell, "Lịch")
    {
        _anchor = _selected = Today;
        var next = new IconButton(Icons.Forward, "Sau", ButtonKind.Secondary, compact: false);
        var today = new AppButton("Hôm nay", ButtonKind.Secondary);
        var previous = new IconButton(Icons.Back, "Trước", ButtonKind.Secondary, compact: false);
        next.Click += (_, _) => Shift(1);
        previous.Click += (_, _) => Shift(-1);
        today.Click += (_, _) => { _anchor = _selected = Today; Reload(); };
        _categoryButton.Click += (_, _) => ChooseCategory();
        _mode.SelectedIndexChanged += (_, _) => { _anchor = _selected; Reload(); };
        Header.AddAction(_categoryButton);
        Header.AddAction(_mode);
        Header.AddAction(next);
        Header.AddAction(today);
        Header.AddAction(previous);
    }

    private CalendarMode Mode => (CalendarMode)_mode.SelectedIndex;

    private void Shift(int step)
    {
        _anchor = Mode switch
        {
            CalendarMode.Day => _anchor.AddDays(step),
            CalendarMode.Week => _anchor.AddDays(7 * step),
            _ => _anchor.AddMonths(step),
        };
        if (Mode == CalendarMode.Day) _selected = _anchor;
        if (Mode == CalendarMode.Week) _selected = _selected.AddDays(7 * step);
        Reload();
    }

    private void ChooseCategory()
    {
        var menu = MenuRenderer.Menu();
        MenuRenderer.Item(menu, "Tất cả danh mục", () => { _categoryId = null; Reload(); }).Tag = new MenuRenderer.DotMark(null);
        foreach (var c in _categories)
            MenuRenderer.Item(menu, c.Category.Name, () => { _categoryId = c.Category.Id; Reload(); }).Tag = new MenuRenderer.DotMark(Theme.ColorOf(c.Category.Color));
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(_categoryButton, new Point(0, _categoryButton.Height + Theme.S(4)));
    }

    public override void Reload()
    {
        var (from, to) = CalendarView.RangeOf(Mode, _anchor);
        IReadOnlyList<OccurrenceRecord> rows = [];
        IReadOnlyList<HabitBoardItem> board = [];
        IReadOnlyList<GoalProgress> goals = [];
        if (!Guard.Run(() =>
            {
                _categories = Services.Categories.List(Session);
                // Một lượt có thể kéo dài tới 24 giờ và tiếp tục trong ngày đầu đang xem.
                var searchFrom = Mode == CalendarMode.Month ? from : from.AddDays(-1);
                rows = Services.Reports.Search(Session, new OccurrenceFilter(searchFrom, to, _categoryId)).Rows
                    .Where(r => r.EndsAt > from.ToDateTime(TimeOnly.MinValue)).ToList();
                board = Services.Reports.Board(Session);
                goals = Services.Reports.Goals(Session);
            }))
            return;
        var icons = board.ToDictionary(b => b.Habit.Id, b => b.Habit.Icon);
        _events = rows.Select(r => new CalendarEvent(r, icons.GetValueOrDefault(r.HabitId, Habit.DefaultIcon))).ToList();
        _deadlines = goals.Where(g => g.Plan.Status is PlanStatus.Active or PlanStatus.Draft && g.Plan.EndDate >= from && g.Plan.EndDate <= to)
            .Select(g => new GoalDeadline(g.Plan.EndDate, g.Plan.Name, g.Plan.Status)).ToList();
        _categoryButton.Text = _categoryId is int id ? _categories.FirstOrDefault(c => c.Category.Id == id)?.Category.Name ?? "Danh mục" : "Tất cả danh mục";
        Header.PerformLayout();

        var monday = CalendarView.WeekStart(_anchor).ToDateTime(TimeOnly.MinValue);
        Header.Title = Mode switch
        {
            CalendarMode.Day => Format.LongDate(_anchor),
            CalendarMode.Week => $"Tuần {ISOWeek.GetWeekOfYear(monday)} · {from:dd/MM} – {to:dd/MM/yyyy}",
            _ => $"Tháng {_anchor.Month}, {_anchor.Year}",
        };
        var dueHere = rows.Where(r => r.Occurrence.DueDate >= from).ToList();
        var stats = CompletionStats.Of(dueHere.Select(r => r.Occurrence), Now);
        Header.Subtitle = rows.Count == 0 ? "Không có lượt nào trong khoảng này"
            : $"{dueHere.Count} lượt · hoàn thành {stats.Done}/{stats.Due} lượt đã đến hạn ({stats.RateText})"
              + (rows.Count > dueHere.Count ? $" · {rows.Count - dueHere.Count} lượt tiếp từ hôm trước" : "")
              + (_deadlines.Count > 0 ? $" · {_deadlines.Count} hạn chót" : "");
        Header.Invalidate();
        if (_selected < from || _selected > to)
            _selected = Today >= from && Today <= to ? Today : from;
        Rebuild(Build);
    }

    private void Build()
    {
        var columns = Body.Add(new Columns(72, 28));
        var calendarCard = new Card(8) { Height = Theme.S(Mode == CalendarMode.Month ? 700 : 660) };
        var view = new CalendarView { Dock = DockStyle.Fill, Today = Today, Now = Now };
        calendarCard.Controls.Add(view);
        view.Show(Mode, _anchor, _events, _deadlines, _selected);
        view.DaySelected += (_, day) => { _selected = day; RebuildSide(columns.Parts[1]); };
        view.EventClicked += (_, e) => ShowEvent(view, e.Event, e.Bounds);
        columns.Parts[0].Add(calendarCard);
        columns.Parts[0].Add(BuildLegend());
        RebuildSide(columns.Parts[1]);
    }

    private static Control BuildLegend()
    {
        var legend = new FlowLayoutPanel { Height = Theme.S(28), BackColor = Theme.Bg, WrapContents = false };
        foreach (var (text, color, glyph) in new[]
                 {
                     ("Hoàn thành", Theme.Success, Icons.Check), ("Bỏ lỡ", Theme.Danger, Icons.Close),
                     ("Chờ thực hiện", Theme.Muted, Icons.Clock), ("Hạn chót mục tiêu", Theme.Warning, Icons.Flag),
                 })
        {
            legend.Controls.Add(new Label
            {
                Text = glyph, Font = Theme.Icon(8.25f), ForeColor = color, Size = new Size(Theme.S(16), legend.Height),
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, Theme.S(3), 0), BackColor = Theme.Bg,
            });
            legend.Controls.Add(new Label
            {
                Text = text, Font = Theme.Small, ForeColor = Theme.Text2, Size = new Size(Draw.Measure(text, Theme.Small).Width, legend.Height),
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, Theme.S(18), 0),
                BackColor = Theme.Bg, UseMnemonic = false,
            });
        }
        return legend;
    }

    private void RebuildSide(Stack side)
    {
        foreach (Control c in side.Controls.Cast<Control>().ToList())
            c.Dispose();
        var day = _selected;
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var items = _events.Where(e => e.Record.Occurrence.DueDate == day ||
                (Mode == CalendarMode.Week && e.Record.Occurrence.DueAt < midnight && e.Record.EndsAt > midnight))
            .OrderBy(e => e.Record.Occurrence.DueAt).ToList();
        var stats = CompletionStats.Of(items.Select(i => i.Record.Occurrence), Now);
        var card = side.Add(new SectionCard(Format.LongDate(day), items.Count == 0 ? "Không có lượt nào" : $"{items.Count} lượt · {stats.RateText}", 18));
        foreach (var deadline in _deadlines.Where(d => d.Day == day))
            card.Body.Add(new Banner($"Hạn chót của mục tiêu \"{deadline.Name}\"", warning: true));
        if (items.Count == 0)
            card.Body.Add(new EmptyState("📅", "Ngày trống", day > Today ? "Chưa có lịch cho ngày này." : "Không có lượt nào cần làm trong ngày này.", emoji: true, height: 180));
        foreach (var item in items)
        {
            var row = card.Body.Add(new TodayRow(new TodayItem(item.Record, item.Icon, 0, false)));
            row.ToggleClicked += (_, _) => Record(item.Record, row);
            row.ValueClicked += (_, _) => ShowEvent(row, item, row.ClientRectangle);
        }

        // Ghi chú nhật ký của ngày (F4.1 – xem lại nhật ký các ngày trước).
        JournalView? journal = null;
        if (day <= Today)
            Guard.Run(() => journal = Services.Journals.GetJournal(Session, day));
        if (journal?.Note is { Length: > 0 } note)
        {
            var noteCard = side.Add(new SectionCard("Ghi chú trong nhật ký", padding: 18));
            noteCard.Body.Add(new Label
            {
                Text = note, Font = Theme.Body, ForeColor = Theme.Text2, BackColor = Theme.Surface, UseMnemonic = false,
                AutoSize = false, Height = Draw.Measure(note, Theme.Body, Theme.S(300), Draw.Wrap).Height + Theme.S(8),
            });
        }
    }

    private bool Recordable(OccurrenceRecord record) =>
        record.PlanStatus is PlanStatus.Active or PlanStatus.Completed
        && record.Occurrence.DueDate <= Today
        && record.Occurrence.DueDate >= Today.AddDays(-HabitOccurrence.CatchUpDays)
        && record.Occurrence.Status != OccurrenceStatus.Missed;

    private void Record(OccurrenceRecord record, TodayRow? row = null)
    {
        var o = record.Occurrence;
        if (!Recordable(record))
        {
            Guard.Info(o.DueDate > Today ? "Chưa đến ngày thực hiện lượt này nên chưa ghi được (BR04)."
                : $"Lượt này đã quá hạn ghi bù {HabitOccurrence.CatchUpDays} ngày hoặc thuộc mục tiêu không còn nhận kết quả.");
            return;
        }
        var done = o.Status == OccurrenceStatus.Done;
        row?.AnimateTo(!done);
        if (Guard.Run(() => Services.Journals.Record(Session, o.Id, done ? 0 : o.TargetSnapshot),
                done ? $"Đã bỏ đánh dấu \"{record.HabitName}\"" : $"Đã hoàn thành \"{record.HabitName}\""))
            BeginInvoke(Reload);
        else
            row?.AnimateTo(done);
    }

    /// <summary>Khung nổi chi tiết một lượt, kèm nút đánh dấu nếu còn trong hạn ghi.</summary>
    private void ShowEvent(Control anchor, CalendarEvent item, Rectangle bounds)
    {
        var r = item.Record;
        var o = r.Occurrence;
        var panel = new Panel { Size = new Size(Theme.S(300), Theme.S(150)), BackColor = Theme.Surface };
        var title = new Label { Text = $"{HabitIcons.Emoji(item.Icon)}  {r.HabitName}", Font = Theme.Title, ForeColor = Theme.Text, AutoSize = false, Width = panel.Width, Height = Theme.S(26), UseMnemonic = false };
        var lines = new Label
        {
            Text = $"{Format.Weekday(o.DueDate.DayOfWeek)} {o.DueAt:dd/MM} · {o.DueAt:HH:mm}–{r.EndsAt:HH:mm}\n{r.CategoryName} · {r.PlanName}\n" +
                   $"Thực tế {(o.ActualValue is { } a ? Format.Number(a) : "–")} / {Format.Number(o.TargetSnapshot)} {r.Unit} · {o.Status.ToVietnamese()}" +
                   (o.BonusPoints > 0 ? " · ★ +1" : ""),
            Font = Theme.Small, ForeColor = Theme.Text2, AutoSize = false, Width = panel.Width, Height = Theme.S(56), Location = new Point(0, Theme.S(30)), UseMnemonic = false,
        };
        panel.Controls.AddRange([title, lines]);
        if (Recordable(r))
        {
            var action = new AppButton(o.Status == OccurrenceStatus.Done ? "Bỏ đánh dấu" : "Đánh dấu hoàn thành", o.Status == OccurrenceStatus.Done ? ButtonKind.Secondary : ButtonKind.Primary,
                Icons.Check, compact: true) { Location = new Point(0, Theme.S(100)) };
            panel.Controls.Add(action);
            ToolStripDropDown? drop = null;
            action.Click += (_, _) => { drop?.Close(); Record(r); };
            drop = Popover.Show(anchor, bounds, panel);
        }
        else
        {
            panel.Height = Theme.S(92);
            Popover.Show(anchor, bounds, panel);
        }
    }
}
