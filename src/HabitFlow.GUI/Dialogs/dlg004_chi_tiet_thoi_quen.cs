using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Dialogs;

/// <summary>Chi tiết một thói quen: chỉ số, heatmap 16 tuần, lịch trong các mục tiêu, lịch sử thực hiện gần đây.</summary>
public sealed class dlg004_chi_tiet_thoi_quen : ModalForm
{
    public dlg004_chi_tiet_thoi_quen(AppServices services, frmMain shell, HabitBoardItem item)
        : base(item.Habit.Name, $"{item.Category.Name} · {item.Habit.Unit} · mục tiêu mặc định {Format.Number(item.Habit.DefaultTarget)}", 820, 780)
    {
        var now = services.Clock.Now;
        var today = DateOnly.FromDateTime(now);
        var color = Theme.ColorOf(item.Category.Color);
        var history = services.Reports.Search(shell.Session, new OccurrenceFilter(HabitId: item.Habit.Id)).Rows;

        if (item.Habit.Description is { } description)
            Content.Add(new Banner(description));

        var kpis = new CardGrid(160) { BackColor = Theme.Surface, Gap = Theme.S(12) };
        foreach (var (label, value, caption, glyph, c, emoji) in new[]
                 {
                     ("Chuỗi hiện tại", $"{item.Streak.Current}", "lượt liên tiếp", "🔥", Theme.Flame, true),
                     ("Dài nhất", $"{item.Streak.Longest}", "lượt liên tiếp", Icons.Star, Theme.Gold, false),
                     ("Tỷ lệ hoàn thành", item.AllTime.RateText, $"{item.AllTime.Done}/{item.AllTime.Due} lượt đến hạn", Icons.Stats, Theme.Success, false),
                     ("Điểm thưởng", $"{item.AllTime.BonusPoints}", "đạt trước giờ hẹn", Icons.Lightning, Theme.Primary, false),
                 })
        {
            var tile = new KpiTile { Height = Theme.S(112) };
            tile.Set(label, value, caption, glyph, c, emoji);
            kpis.Controls.Add(tile);
        }
        Content.Add(new SectionLabel("TỔNG QUAN"));
        Content.Add(kpis);

        // Heatmap 16 tuần gần nhất (tính theo ngày).
        var start = CalendarView.WeekStart(today).AddDays(-7 * 15);
        var byDay = history.ToLookup(r => r.Occurrence.DueDate);
        var cells = new List<HeatCell>();
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            var rows = byDay[day].ToList();
            var stats = CompletionStats.Of(rows.Select(r => r.Occurrence), now);
            cells.Add(new HeatCell(day, stats.Due, stats.Done, rows.Count > 0));
        }
        var heat = new Heatmap { Color = color };
        heat.SetData(cells);
        Content.Add(new SectionLabel("16 TUẦN GẦN ĐÂY", "Đậm: hoàn thành · nhạt: làm một phần · đỏ nhạt: bỏ lỡ · xám: không có lịch"));
        Content.Add(heat);

        Content.Add(new SectionLabel("LỊCH TRONG MỤC TIÊU"));
        if (item.Schedules.Count == 0)
            Content.Add(new Banner("Thói quen chưa có lịch. Mở \"Chỉnh sửa\" để đặt lịch trong một mục tiêu.", warning: true));
        foreach (var s in item.Schedules)
            Content.Add(new Banner($"{s.PlanName} ({s.PlanStatus.ToVietnamese()}): {s.Frequency} lúc {s.StartTime:HH:mm}, {Format.Minutes(s.DurationMinutes)}, " +
                                   $"mục tiêu {Format.Number(s.Target)} {item.Habit.Unit}" + (s.ReminderMinutesBefore is { } r ? $", nhắc trước {r} phút" : "")));

        Content.Add(new SectionLabel("LỊCH SỬ GẦN ĐÂY"));
        var table = Table.Create();
        table.Column("Date", "Ngày", 90);
        table.Column("Time", "Giờ", 60, numeric: true);
        table.Column("Plan", "Mục tiêu", 150);
        table.Column("Result", "Thực tế / mục tiêu", 120, numeric: true);
        table.Column("Status", "Trạng thái", 110, pill: true);
        foreach (var r in history.Where(r => r.Occurrence.DueAt <= now).OrderByDescending(r => r.Occurrence.DueAt).Take(15))
        {
            var o = r.Occurrence;
            table.Rows.Add(o.DueAt.ToString("dd/MM/yyyy"), o.DueAt.ToString("HH:mm"), r.PlanName,
                $"{(o.ActualValue is { } a ? Format.Number(a) : "–")} / {Format.Number(o.TargetSnapshot)}", o.Status.ToVietnamese());
        }
        Table.FitRows(table, 2, 15);
        if (table.Rows.Count == 0)
            Content.Add(new Banner("Chưa có lượt nào đến hạn."));
        else
            Content.Add(table);

        var edit = AddFooter(new AppButton("Chỉnh sửa", ButtonKind.Primary, Icons.Edit));
        edit.Click += (_, _) =>
        {
            Close();
            using var dialog = new dlg001_thoi_quen(services, shell, item.Habit.Id);
            if (dialog.ShowModal(shell) == DialogResult.OK)
                shell.RefreshCurrent();
        };
        var close = AddFooter(new AppButton("Đóng"));
        close.Click += (_, _) => Close();
        CancelButton = close;
    }
}
