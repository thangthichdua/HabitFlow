using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F5 – Thống kê: chỉ số tổng hợp, xu hướng theo ngày, thói quen duy trì tốt nhất / hay bỏ lỡ, và bốn bảng chi tiết
/// R1 (kế hoạch &amp; thực hiện theo tuần/tháng), R2 (mức duy trì), R3 (chưa hoàn thành), Lịch sử (tra cứu). Xuất Excel/PDF qua IReportExporter.
/// </summary>
public sealed class frm005_thong_ke : Page
{
    private static readonly string[] Ranges = ["7 ngày", "30 ngày", "Tháng này", "3 tháng"];
    private static readonly string[] Reports = ["Theo kỳ (R1)", "Mức duy trì (R2)", "Chưa hoàn thành (R3)", "Lịch sử"];
    private readonly Segmented _range = new(Ranges) { SelectedIndex = 3 };
    private readonly AppButton _categoryButton = new("Tất cả danh mục", ButtonKind.Secondary, Icons.Filter);
    private readonly AppButton _export = new("Xuất báo cáo", ButtonKind.Secondary, Icons.Download);
    private int? _categoryId;
    private int _report;
    private int _period = 1;
    private int _status;
    private IReadOnlyList<CategorySummary> _categories = [];
    private DataGridView? _table;

    public frm005_thong_ke(AppServices services, frmMain shell) : base(services, shell, "Thống kê")
    {
        _range.SelectedIndexChanged += (_, _) => Reload();
        _categoryButton.Click += (_, _) => ChooseCategory();
        _export.Click += (_, _) => ChooseExport();
        Header.AddAction(_export);
        Header.AddAction(_categoryButton);
        Header.AddAction(_range);
    }

    private (DateOnly From, DateOnly To) Period()
    {
        var today = Today;
        return _range.SelectedIndex switch
        {
            0 => (today.AddDays(-6), today),
            1 => (today.AddDays(-29), today),
            2 => (new DateOnly(today.Year, today.Month, 1), today),
            _ => (new DateOnly(today.Year, today.Month, 1).AddMonths(-2), today),
        };
    }

    private void ChooseCategory()
    {
        var menu = MenuRenderer.Menu();
        menu.ShowImageMargin = false;
        MenuRenderer.Item(menu, "Tất cả danh mục", () => { _categoryId = null; Reload(); }).Tag = new MenuRenderer.DotMark(null);
        foreach (var c in _categories)
            MenuRenderer.Item(menu, c.Category.Name, () => { _categoryId = c.Category.Id; Reload(); }).Tag = new MenuRenderer.DotMark(Theme.ColorOf(c.Category.Color));
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(_categoryButton, new Point(0, _categoryButton.Height + Theme.S(4)));
    }

    public override void Reload()
    {
        var (from, to) = Period();
        var filter = new ReportFilter(from, to, _categoryId);
        IReadOnlyList<PeriodRow> days = [];
        IReadOnlyList<RetentionRow> retention = [];
        IReadOnlyList<HabitBoardItem> board = [];
        if (!Guard.Run(() =>
            {
                _categories = Services.Categories.List(Session);
                days = Services.Reports.Daily(Session, from, to, _categoryId);
                retention = Services.Reports.Retention(Session, filter);
                board = Services.Reports.Board(Session);
            }))
            return;
        _categoryButton.Text = _categoryId is int id ? _categories.FirstOrDefault(c => c.Category.Id == id)?.Category.Name ?? "Danh mục" : "Tất cả danh mục";
        Header.PerformLayout();
        Header.Subtitle = $"Từ {from:dd/MM/yyyy} đến {to:dd/MM/yyyy}" + (_categoryId is null ? "" : $" · {_categoryButton.Text}");
        Header.Invalidate();
        var look = board.ToDictionary(b => b.Habit.Id, b => (b.Habit.Icon, Theme.ColorOf(b.Category.Color)));

        Rebuild(() =>
        {
            var total = new CompletionStats(days.Sum(d => d.Stats.Due), days.Sum(d => d.Stats.Done), days.Sum(d => d.Stats.BonusPoints));
            var kpis = Body.Add(new CardGrid(220));
            var rate = new KpiTile { MemoryKey = "stats.rate" };
            rate.Set("Tỷ lệ hoàn thành", total.RateText, $"{total.Done}/{total.Due} lượt đã đến hạn", Icons.Stats, Theme.Primary,
                ring: total.Rate is { } r ? (float)(r / 100m) : 0);
            var done = new KpiTile();
            done.Set("Lượt hoàn thành", $"{total.Done}", $"bỏ lỡ hoặc chưa xong {total.Due - total.Done} lượt", Icons.Check, Theme.Success);
            var bestStreak = retention.OrderByDescending(x => x.Streak.Longest).FirstOrDefault();
            var streak = new KpiTile();
            streak.Set("Chuỗi dài nhất trong kỳ", $"{bestStreak?.Streak.Longest ?? 0}", bestStreak is null ? "Chưa có dữ liệu" : $"lượt liên tiếp · {bestStreak.HabitName}",
                "🔥", Theme.Flame, emoji: true);
            var bonus = new KpiTile();
            bonus.Set("Điểm thưởng", $"{total.BonusPoints}", "hoàn thành trước giờ hẹn", Icons.Star, Theme.Gold);
            kpis.Controls.AddRange([rate, done, streak, bonus]);

            var columns = Body.Add(new Columns(62, 38));
            // Kỳ dài (> 5 tuần) gộp theo tuần để đường xu hướng đọc được, không bị răng cưa theo từng ngày.
            var weekly = days.Count > 35;
            var points = weekly
                ? days.GroupBy(d => CalendarView.WeekStart(d.Start))
                    .Select(g => new DayPoint(g.Key, new CompletionStats(g.Sum(d => d.Stats.Due), g.Sum(d => d.Stats.Done), g.Sum(d => d.Stats.BonusPoints)), g.Key > Today))
                    .ToList()
                : days.Select(d => new DayPoint(d.Start, d.Stats, d.Start > Today)).ToList();
            var trend = new SectionCard(weekly ? "Xu hướng hoàn thành theo tuần" : "Xu hướng hoàn thành theo ngày",
                $"Tỷ lệ = lượt đạt / lượt đã đến hạn mỗi {(weekly ? "tuần" : "ngày")} (BR06). Rê chuột để xem chi tiết.", 18);
            var chart = new TrendChart { Height = Theme.S(260), Weekly = weekly };
            chart.SetData(points);
            trend.Body.Add(chart);
            columns.Parts[0].Add(trend);

            var ranked = retention.Where(x => x.Stats.Due > 0).ToList();
            RankItem Rank(RetentionRow x, string caption) =>
                new(HabitIcons.Emoji(look.TryGetValue(x.HabitId, out var l) ? l.Icon : null), look.TryGetValue(x.HabitId, out var c) ? c.Item2 : Theme.Primary,
                    x.HabitName, caption, x.Stats.Rate);
            var best = new SectionCard("Duy trì tốt nhất", padding: 18);
            var bestList = new RankList { EmptyText = "Chưa có lượt nào đến hạn trong kỳ" };
            bestList.SetData(ranked.OrderByDescending(x => x.Stats.Rate).ThenByDescending(x => x.Streak.Current).Take(3)
                .Select(x => Rank(x, $"{x.Stats.Done}/{x.Stats.Due} lượt · chuỗi {x.Streak.Current}")).ToList());
            best.Body.Add(bestList);
            var missed = new SectionCard("Hay bỏ lỡ", padding: 18);
            var missedList = new RankList { EmptyText = "Không có thói quen nào bị bỏ lỡ 🎉" };
            missedList.SetData(ranked.Where(x => x.Stats.Done < x.Stats.Due).OrderBy(x => x.Stats.Rate).ThenByDescending(x => x.Stats.Due - x.Stats.Done).Take(3)
                .Select(x => Rank(x, $"chưa đạt {x.Stats.Due - x.Stats.Done}/{x.Stats.Due} lượt")).ToList());
            missed.Body.Add(missedList);
            columns.Parts[1].Add(best);
            columns.Parts[1].Add(missed);

            Body.Add(BuildReports(filter));
        });
    }

    private Control BuildReports(ReportFilter filter)
    {
        var card = new SectionCard("Báo cáo chi tiết", "Số liệu giống bảng xuất Excel/PDF.", 18);
        var tabs = new Segmented(Reports) { SelectedIndex = _report };
        tabs.SelectedIndexChanged += (_, _) => { _report = tabs.SelectedIndex; BeginInvoke(Reload); };
        var bar = new Panel { Height = Theme.S(40), BackColor = Theme.Surface };
        bar.Controls.Add(tabs);
        if (_report == 0)
        {
            var period = new Segmented("Theo tuần", "Theo tháng") { SelectedIndex = _period };
            period.SelectedIndexChanged += (_, _) => { _period = period.SelectedIndex; BeginInvoke(Reload); };
            bar.Controls.Add(period);
            bar.Resize += (_, _) => period.Location = new Point(bar.Width - period.Width, 0);
        }
        else if (_report == 3)
        {
            var status = new Segmented("Tất cả", "Hoàn thành", "Bỏ lỡ", "Chờ") { SelectedIndex = _status };
            status.SelectedIndexChanged += (_, _) => { _status = status.SelectedIndex; BeginInvoke(Reload); };
            bar.Controls.Add(status);
            bar.Resize += (_, _) => status.Location = new Point(bar.Width - status.Width, 0);
        }
        card.Body.Add(bar);

        var table = Table.Create();
        _table = table;
        if (!Guard.Run(() => Fill(table, filter)))
            return card;
        Table.FitRows(table, 3, 14);
        if (table.Rows.Count == 0)
            card.Body.Add(new EmptyState(Icons.List, "Không có dữ liệu", "Thử chọn khoảng thời gian dài hơn hoặc bỏ lọc danh mục.", height: 170));
        else
            card.Body.Add(table);
        return card;
    }

    private void Fill(DataGridView table, ReportFilter filter)
    {
        switch (_report)
        {
            case 0:
                table.Column("Period", "Kỳ", 180);
                table.Column("Due", "Đến hạn", 80, numeric: true);
                table.Column("Done", "Hoàn thành", 80, numeric: true);
                table.Column("Rate", "Tỷ lệ", 80, numeric: true);
                table.Column("Bonus", "Điểm thưởng", 80, numeric: true);
                var periods = Services.Reports.PlanVsActual(Session, filter, _period == 0 ? ReportPeriod.Week : ReportPeriod.Month);
                foreach (var p in periods)
                    table.Rows.Add(p.Label, p.Stats.Due, p.Stats.Done, p.Stats.RateText, p.Stats.BonusPoints);
                if (periods.Count > 0)
                {
                    var t = new CompletionStats(periods.Sum(p => p.Stats.Due), periods.Sum(p => p.Stats.Done), periods.Sum(p => p.Stats.BonusPoints));
                    var i = table.Rows.Add("Tổng", t.Due, t.Done, t.RateText, t.BonusPoints);
                    table.Rows[i].DefaultCellStyle.Font = Theme.BodyStrong;
                    table.Rows[i].DefaultCellStyle.BackColor = Theme.SurfaceAlt;
                }
                break;
            case 1:
                table.Column("Habit", "Thói quen", 150);
                table.Column("Category", "Danh mục", 110);
                table.Column("Current", "Chuỗi hiện tại", 90, numeric: true);
                table.Column("Longest", "Chuỗi dài nhất", 90, numeric: true);
                table.Column("Ratio", "Hoàn thành / đến hạn", 120, numeric: true);
                table.Column("Rate", "Tỷ lệ", 80, numeric: true);
                foreach (var r in Services.Reports.Retention(Session, filter))
                    table.Rows.Add(r.HabitName, r.CategoryName, r.Streak.Current, r.Streak.Longest, $"{r.Stats.Done} / {r.Stats.Due}", r.Stats.RateText);
                break;
            case 2:
                AddOccurrenceColumns(table);
                foreach (var r in Services.Reports.Incomplete(Session, filter))
                    AddOccurrence(table, r.Record, r.Missing);
                break;
            default:
                AddOccurrenceColumns(table);
                var status = _status switch { 1 => OccurrenceStatus.Done, 2 => OccurrenceStatus.Missed, 3 => OccurrenceStatus.Pending, _ => (OccurrenceStatus?)null };
                var rows = Services.Reports.Search(Session, new OccurrenceFilter(filter.From, filter.To, filter.CategoryId, Status: status)).Rows;
                foreach (var r in rows.Where(r => r.Occurrence.DueAt <= Now).OrderByDescending(r => r.Occurrence.DueAt))
                    AddOccurrence(table, r, r.Occurrence.Status == OccurrenceStatus.Done ? 0 : Math.Max(0, r.Occurrence.TargetSnapshot - (r.Occurrence.ActualValue ?? 0)));
                break;
        }
    }

    private static void AddOccurrenceColumns(DataGridView table)
    {
        table.Column("Date", "Ngày", 90);
        table.Column("Time", "Giờ", 60, numeric: true);
        table.Column("Habit", "Thói quen", 130);
        table.Column("Goal", "Mục tiêu", 150);
        table.Column("Target", "Mục tiêu lượt", 90, numeric: true);
        table.Column("Actual", "Thực tế", 80, numeric: true);
        table.Column("Missing", "Còn thiếu", 80, numeric: true);
        table.Column("Status", "Trạng thái", 110, pill: true);
    }

    private static void AddOccurrence(DataGridView table, OccurrenceRecord r, decimal missing)
    {
        var o = r.Occurrence;
        table.Rows.Add(o.DueAt.ToString("dd/MM/yyyy"), o.DueAt.ToString("HH:mm"), r.HabitName, r.PlanName, $"{Format.Number(o.TargetSnapshot)} {r.Unit}",
            o.ActualValue is { } a ? Format.Number(a) : "–", Format.Number(missing), o.Status == OccurrenceStatus.Pending ? "Chờ ghi bù" : o.Status.ToVietnamese());
    }

    private void ChooseExport()
    {
        var menu = MenuRenderer.Menu();
        foreach (var exporter in Services.Exporters)
            MenuRenderer.Item(menu, $"Xuất {exporter.Name}", () => BeginInvoke(async () => await ExportAsync(exporter)), Icons.Download);
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(_export, new Point(0, _export.Height + Theme.S(4)));
    }

    private async Task ExportAsync(IReportExporter exporter)
    {
        if (_table is null || _table.IsDisposed || _table.Rows.Count == 0)
        {
            Guard.Info("Bảng hiện tại không có dữ liệu để xuất. Hãy chọn khoảng thời gian khác.");
            return;
        }
        var (from, to) = Period();
        var title = _report switch
        {
            0 => $"Báo cáo kế hoạch và thực hiện theo {(_period == 0 ? "tuần" : "tháng")}",
            1 => "Báo cáo mức duy trì thói quen",
            2 => "Báo cáo lượt chưa hoàn thành",
            _ => "Lịch sử thực hiện",
        };
        using var dialog = new SaveFileDialog { Filter = exporter.FileFilter, FileName = $"HabitFlow_{Reports[_report].Split(' ')[0]}_{DateTime.Now:yyyyMMdd}" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        var report = Table.ToReport(_table, title, $"{Session.FullName} · từ {from:dd/MM/yyyy} đến {to:dd/MM/yyyy} · {_categoryButton.Text}");
        var path = dialog.FileName;
        _export.Busy = true;
        try
        {
            await Task.Run(() => exporter.Export(report, path));
            Toast.Show(Shell, $"Đã xuất {exporter.Name}: {Path.GetFileName(path)}");
        }
        catch (IOException)
        {
            Guard.Fail("Không ghi được tệp — có thể tệp đang mở trong chương trình khác.");
        }
        catch (UnauthorizedAccessException)
        {
            Guard.Fail("Không có quyền ghi vào thư mục đã chọn.");
        }
        finally { _export.Busy = false; }
    }
}
