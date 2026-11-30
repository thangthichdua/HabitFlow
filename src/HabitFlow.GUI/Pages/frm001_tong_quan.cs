using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// Tổng quan (F5.1 + F4.1): lời chào, 4 chỉ số trong ngày/tuần/tháng, danh sách việc hôm nay với nút hoàn thành
/// một chạm (ghi nhật ký UC05), ghi chú ngày, tiến độ tuần, mục tiêu đang theo đuổi và chuỗi ngày đang giữ.
/// </summary>
public sealed class frm001_tong_quan : Page
{
    private int _filter;
    private string _note = "";

    public frm001_tong_quan(AppServices services, frmMain shell) : base(services, shell, "Tổng quan")
    {
        var newHabit = new AppButton("Thói quen mới", ButtonKind.Primary, Icons.Add);
        newHabit.Click += (_, _) => Shell.NewHabit();
        var calendar = new AppButton("Mở lịch", ButtonKind.Secondary, Icons.Calendar);
        calendar.Click += (_, _) => Shell.Navigate("calendar");
        Header.AddAction(newHabit);
        Header.AddAction(calendar);
    }

    public override void Reload()
    {
        var now = Now;
        var today = Today;
        IReadOnlyList<HabitBoardItem> board = [];
        JournalView journal = null!;
        IReadOnlyList<PeriodRow> week = [], last7 = [], prev7 = [], month = [];
        IReadOnlyList<GoalProgress> goals = [];
        var weekStart = CalendarView.WeekStart(today);
        if (!Guard.Run(() =>
            {
                board = Services.Reports.Board(Session);
                journal = Services.Journals.GetToday(Session);
                week = Services.Reports.Daily(Session, weekStart, weekStart.AddDays(6));
                last7 = Services.Reports.Daily(Session, today.AddDays(-6), today);
                prev7 = Services.Reports.Daily(Session, today.AddDays(-13), today.AddDays(-7));
                month = Services.Reports.Daily(Session, new DateOnly(today.Year, today.Month, 1), today);
                goals = Services.Reports.Goals(Session);
            }))
            return;

        Header.Title = $"{Format.Greeting(now)}, {Draw.GivenName(Session.FullName)}";
        var byHabit = board.ToDictionary(b => b.Habit.Id);
        var items = journal.Rows
            .Select(r => new TodayItem(r.Record, byHabit.TryGetValue(r.Record.HabitId, out var b) ? b.Habit.Icon : Habit.DefaultIcon,
                b?.Streak.Current ?? 0, r.IsCatchUp))
            .OrderBy(i => i.Record.Occurrence.DueAt)
            .ToList();
        var todays = items.Where(i => !i.IsCatchUp).ToList();
        var done = todays.Count(i => i.Record.Occurrence.Status == OccurrenceStatus.Done);
        var left = todays.Count - done;
        Header.Subtitle = $"{Format.LongDate(today)} · " + (todays.Count == 0 ? "hôm nay không có lịch"
            : left == 0 ? "bạn đã hoàn thành mọi việc hôm nay 🎉" : $"còn {left} việc cần làm hôm nay");
        Header.Invalidate();
        _note = journal.Note ?? "";

        Rebuild(() =>
        {
            Body.Add(BuildKpis(todays.Count, done, last7, prev7, month, board));
            var columns = Body.Add(new Columns(62, 38));
            columns.Parts[0].Add(BuildToday(items));
            columns.Parts[0].Add(BuildNote());
            columns.Parts[1].Add(BuildWeek(week, today));
            columns.Parts[1].Add(BuildGoals(goals, today));
            columns.Parts[1].Add(BuildStreaks(board));
        });
    }

    private static CompletionStats Sum(IEnumerable<PeriodRow> rows) =>
        new(rows.Sum(r => r.Stats.Due), rows.Sum(r => r.Stats.Done), rows.Sum(r => r.Stats.BonusPoints));

    private Control BuildKpis(int total, int done, IReadOnlyList<PeriodRow> last7, IReadOnlyList<PeriodRow> prev7,
        IReadOnlyList<PeriodRow> month, IReadOnlyList<HabitBoardItem> board)
    {
        var grid = new CardGrid(220) { Gap = Theme.S(Theme.Gap) };
        var today = new KpiTile { MemoryKey = "dash.today" };
        today.Set("Hoàn thành hôm nay", total == 0 ? "—" : $"{done}/{total}",
            total == 0 ? "Không có lịch hôm nay" : $"{Math.Round(100m * done / total)}% · còn {total - done} việc",
            Icons.Check, Theme.Primary, ring: total == 0 ? 0 : (float)done / total);

        var recent = Sum(last7);
        var before = Sum(prev7);
        var delta = recent.Rate is { } a && before.Rate is { } b ? a - b : (decimal?)null;
        var rate = new KpiTile();
        rate.Set("Tỷ lệ 7 ngày qua", recent.RateText,
            delta is { } d ? $"{(d >= 0 ? "▲" : "▼")} {Format.Number(Math.Abs(d))} điểm so với 7 ngày trước" : $"{recent.Done}/{recent.Due} lượt đã đến hạn",
            Icons.Stats, Theme.Success);

        var best = board.Where(i => !i.Habit.IsArchived).OrderByDescending(i => i.Streak.Current).FirstOrDefault();
        var streak = new KpiTile();
        streak.Set("Chuỗi tốt nhất", best is { Streak.Current: > 0 } ? $"{best.Streak.Current}" : "0",
            best is { Streak.Current: > 0 } ? $"lượt liên tiếp · {best.Habit.Name}" : "Hoàn thành liên tiếp để tạo chuỗi", "🔥", Theme.Flame, emoji: true);

        var bonus = new KpiTile();
        var monthStats = Sum(month);
        bonus.Set("Điểm thưởng tháng này", $"{monthStats.BonusPoints}", "Hoàn thành trước giờ hẹn được +1", Icons.Star, Theme.Gold);

        grid.Controls.AddRange([today, rate, streak, bonus]);
        return grid;
    }

    private Control BuildToday(IReadOnlyList<TodayItem> items)
    {
        var card = new SectionCard("Việc hôm nay", padding: 18);
        card.Body.Gap = Theme.S(2);
        var filter = new Segmented("Tất cả", "Cần làm", "Đã xong") { SelectedIndex = _filter };
        filter.SelectedIndexChanged += (_, _) => { _filter = filter.SelectedIndex; BeginInvoke(Reload); };
        card.AddAction(filter);
        var todays = items.Where(i => !i.IsCatchUp).ToList();
        var catchUp = items.Where(i => i.IsCatchUp).ToList();
        card.Subtitle = todays.Count == 0 ? "" : $"{todays.Count(i => i.Record.Occurrence.Status == OccurrenceStatus.Done)}/{todays.Count} lượt đã xong";

        bool Keep(TodayItem i) => _filter switch
        {
            1 => i.Record.Occurrence.Status != OccurrenceStatus.Done,
            2 => i.Record.Occurrence.Status == OccurrenceStatus.Done,
            _ => true,
        };

        var shown = todays.Where(Keep).ToList();
        if (todays.Count == 0)
        {
            var plan = new AppButton("Lập mục tiêu", ButtonKind.Soft, Icons.Goals);
            plan.Click += (_, _) => Shell.Navigate("goals");
            card.Body.Add(new EmptyState("🌤", "Hôm nay bạn rảnh tay", "Chưa có lượt nào trong lịch hôm nay. Tạo mục tiêu và đặt lịch cho thói quen để bắt đầu.",
                plan, emoji: true, height: 230));
        }
        else if (shown.Count == 0)
            card.Body.Add(new EmptyState(_filter == 1 ? "🎉" : "⏳", _filter == 1 ? "Xong hết rồi!" : "Chưa có lượt nào xong",
                _filter == 1 ? "Mọi việc hôm nay đã hoàn thành. Nghỉ ngơi thôi." : "Bấm vào vòng tròn bên trái mỗi việc để đánh dấu hoàn thành.",
                emoji: true, height: 170));
        foreach (var item in shown)
            card.Body.Add(Row(item));

        if (catchUp.Count > 0)
        {
            card.Body.Add(new Label
            {
                Text = $"GHI BÙ · CÒN HẠN {HabitOccurrence.CatchUpDays} NGÀY", Font = Theme.Caption, ForeColor = Theme.Warning, Height = Theme.S(26),
                TextAlign = ContentAlignment.BottomLeft, BackColor = Theme.Surface, UseMnemonic = false, Padding = new Padding(Theme.S(10), 0, 0, 0),
            });
            foreach (var item in catchUp.Where(Keep))
                card.Body.Add(Row(item));
        }
        return card;
    }

    private TodayRow Row(TodayItem item)
    {
        var row = new TodayRow(item);
        row.ToggleClicked += (_, _) => Toggle(row);
        row.ValueClicked += (_, area) => EnterValue(row, area);
        return row;
    }

    /// <summary>Một chạm: chưa đạt → ghi bằng mục tiêu; đã đạt → bỏ đánh dấu (ghi 0).</summary>
    private void Toggle(TodayRow row)
    {
        var o = row.Item.Record.Occurrence;
        var done = o.Status == OccurrenceStatus.Done;
        var value = done ? 0 : o.TargetSnapshot;
        row.AnimateTo(!done);
        if (!Guard.Run(() => Services.Journals.Record(Session, o.Id, value)))
        {
            row.AnimateTo(done);
            return;
        }
        if (!done)
        {
            var bonus = o.DueAt > Now && !row.Item.IsCatchUp;
            Toast.Show(Shell, bonus ? $"Hoàn thành \"{row.Item.Record.HabitName}\" trước giờ hẹn · +1 điểm thưởng" : $"Đã hoàn thành \"{row.Item.Record.HabitName}\"");
        }
        var timer = new System.Windows.Forms.Timer { Interval = 380 };
        timer.Tick += (_, _) => { timer.Dispose(); Reload(); };
        timer.Start();
    }

    /// <summary>Nhập lượng thực tế (ví dụ đọc được 12/20 trang) trong khung nổi cạnh dòng.</summary>
    private void EnterValue(TodayRow row, Rectangle area)
    {
        var o = row.Item.Record.Occurrence;
        var panel = new Panel { Size = new Size(Theme.S(250), Theme.S(118)), BackColor = Theme.Surface };
        var field = new NumberField($"Thực tế ({row.Item.Record.Unit}) · mục tiêu {Format.Number(o.TargetSnapshot)}") { Width = Theme.S(250) };
        field.Value = o.ActualValue ?? o.TargetSnapshot;
        var save = new AppButton("Lưu", ButtonKind.Primary, compact: true);
        var full = new AppButton("Đủ mục tiêu", ButtonKind.Soft, compact: true);
        panel.Controls.AddRange([field, save, full]);
        save.Location = new Point(panel.Width - save.PreferredSize.Width, field.Bottom - Theme.S(6));
        full.Location = new Point(save.Left - full.PreferredSize.Width - Theme.S(8), field.Bottom - Theme.S(6));
        var drop = Popover.Show(row, area, panel);
        field.Input.SelectAll();
        field.FocusInput();
        void Commit(decimal value)
        {
            if (value < 0)
            {
                field.Error = "Không nhận số âm.";
                return;
            }
            drop.Close();
            if (Guard.Run(() => Services.Journals.Record(Session, o.Id, value),
                    value >= o.TargetSnapshot ? $"Đã ghi {Format.Number(value)} {row.Item.Record.Unit} · đạt mục tiêu" : $"Đã ghi {Format.Number(value)}/{Format.Number(o.TargetSnapshot)} {row.Item.Record.Unit}"))
                Reload();
        }
        save.Click += (_, _) => { if (field.TryRead(out var v, "Thực tế")) Commit(v); };
        full.Click += (_, _) => Commit(o.TargetSnapshot);
        field.Input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && field.TryRead(out var v, "Thực tế")) { e.SuppressKeyPress = true; Commit(v); } };
    }

    private Control BuildNote()
    {
        var card = new SectionCard("Ghi chú hôm nay", "Cảm nhận, điều làm tốt, điều cần cải thiện — lưu vào nhật ký ngày.", 18);
        var note = new TextField(null, "Hôm nay bạn thấy thế nào?", lines: 3) { Text = _note };
        var status = new Label { Text = "", AutoSize = true, Font = Theme.Caption, ForeColor = Theme.Muted, BackColor = Theme.Surface, UseMnemonic = false };
        card.AddAction(status);
        note.Input.Leave += (_, _) =>
        {
            if (note.Text == _note)
                return;
            if (Guard.Run(() => Services.Journals.SaveNote(Session, note.Text)))
            {
                _note = note.Text;
                status.Text = $"Đã lưu lúc {Now:HH:mm}";
            }
        };
        note.Input.TextChanged += (_, _) => status.Text = note.Text == _note ? status.Text : "Chưa lưu · tự lưu khi rời ô";
        card.Body.Add(note);
        return card;
    }

    private static Control BuildWeek(IReadOnlyList<PeriodRow> week, DateOnly today)
    {
        // Tiến độ trong ngày = lượt đạt / mọi lượt có lịch của ngày đó (kể cả chưa đến giờ),
        // nên hôm nay có 2 việc mà mới xong 1 thì là 50%, không phải 100%.
        CompletionStats Progress(PeriodRow w) => new(w.Scheduled, w.Stats.Done, w.Stats.BonusPoints);
        var stats = new CompletionStats(week.Where(w => w.Start <= today).Sum(w => w.Scheduled), week.Where(w => w.Start <= today).Sum(w => w.Stats.Done), 0);
        var monday = week[0].Start.ToDateTime(TimeOnly.MinValue);
        var card = new SectionCard("Tiến độ tuần",
            $"Tuần {System.Globalization.ISOWeek.GetWeekOfYear(monday)} · " + (stats.Due == 0 ? "chưa có lượt đến hạn" : $"trung bình {stats.RateText}"), 18);
        var bars = new WeekBars { Today = today, Height = Theme.S(150), MemoryKey = "dash.week" };
        bars.SetData(week.Select(w => new DayPoint(w.Start, Progress(w), w.Start > today)).ToList());
        card.Body.Add(bars);
        return card;
    }

    private Control BuildGoals(IReadOnlyList<GoalProgress> goals, DateOnly today)
    {
        var active = goals.Where(g => g.Plan.Status == PlanStatus.Active).OrderByDescending(g => g.Plan.Priority).ThenBy(g => g.Plan.EndDate).ToList();
        var card = new SectionCard("Mục tiêu đang theo đuổi", padding: 18);
        var all = new LinkText("Xem tất cả");
        all.Click += (_, _) => Shell.Navigate("goals");
        card.AddAction(all);
        if (active.Count == 0)
        {
            var create = new AppButton("Tạo mục tiêu", ButtonKind.Soft, Icons.Add);
            create.Click += (_, _) => Shell.Navigate("goals");
            card.Body.Add(new EmptyState(Icons.Goals, "Chưa có mục tiêu nào đang chạy", "Gom các thói quen vào một mục tiêu có hạn chót để theo dõi tiến độ.", create, height: 210));
        }
        foreach (var goal in active.Take(3))
        {
            var row = card.Body.Add(new GoalRow(goal, today));
            row.Click += (_, _) => Shell.Navigate("goals");
        }
        return card;
    }

    private static Control BuildStreaks(IReadOnlyList<HabitBoardItem> board)
    {
        var card = new SectionCard("Chuỗi đang giữ", "Số lượt hoàn thành liên tiếp, không tính ngày không có lịch.", 18);
        var list = new StreakList();
        list.SetData(board.Where(b => b.Streak.Current > 0 && !b.Habit.IsArchived).OrderByDescending(b => b.Streak.Current).Take(4).ToList());
        if (list.Height < Theme.S(50))
            list.Height = Theme.S(50);
        card.Body.Add(list);
        return card;
    }
}
