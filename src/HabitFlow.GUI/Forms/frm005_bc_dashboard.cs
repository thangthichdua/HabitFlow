using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F5 – dashboard Hôm nay (F5.1), R1 kế hoạch &amp; thực hiện (F5.2), R2 duy trì (F5.3), R3 chưa hoàn thành (F5.4), xuất tệp (F5.5).</summary>
public sealed class frm005_bc_dashboard : ChildForm
{
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Font = Theme.Body, Padding = new Point(14, 5) };
    private readonly FlowLayoutPanel _filter;
    private readonly RadioButton _week = new() { Text = "Tuần", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
    private readonly RadioButton _month = new() { Text = "Tháng", AutoSize = true, Checked = true, Margin = new Padding(0, 6, 16, 0) };
    private readonly Label _periodLabel = Theme.FieldLabel("Kỳ");
    private readonly DateTimePicker _from = Theme.DatePicker();
    private readonly DateTimePicker _to = Theme.DatePicker();
    private readonly ComboBox _category = Theme.Combo(150);
    private readonly ComboBox _plan = Theme.Combo(200);

    // Hôm nay
    private readonly Label _todayTitle = Theme.Heading("");
    private readonly Label _todayBonus = Theme.Hint("");
    private readonly Label _todaySummary = new() { AutoSize = true, Font = Theme.Title, ForeColor = Theme.Ink, Margin = new Padding(0, 4, 0, 4) };
    private readonly ProgressLine _todayBar = new() { Height = 14, Width = 600, Margin = new Padding(0, 0, 0, 12) };
    private readonly TableLayoutPanel _categories = new() { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Top };
    private readonly DataGridView _upcoming = Theme.Grid();

    // R1, R2, R3
    private readonly BarChart _r1Chart = new() { Dock = DockStyle.Top, Height = 230, Title = "Tỷ lệ hoàn thành theo kỳ (%)", SeriesNames = ["Tỷ lệ"], FixedMax = 100 };
    private readonly DataGridView _r1 = Theme.Grid();
    private readonly BarChart _r2Chart = new()
    {
        Dock = DockStyle.Top, Height = 230, Title = "Streak hiện tại / dài nhất", SeriesNames = ["Streak hiện tại", "Streak dài nhất"],
        SeriesColors = [Theme.Primary, ColorTranslator.FromHtml("#8FA9BF")],
    };
    private readonly DataGridView _r2 = Theme.Grid();
    private readonly DataGridView _r3 = Theme.Grid();
    private readonly Label _r3Summary = Theme.Hint("");

    public frm005_bc_dashboard(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("To", _to);
        var today = DateOnly.FromDateTime(services.Clock.Now);
        _from.Value = new DateTime(today.Year, today.Month, 1).AddMonths(-2);
        _to.Value = today.ToDateTime(TimeOnly.MinValue);
        _week.CheckedChanged += (_, _) => { if (_week.Checked) LoadReports(); };
        _month.CheckedChanged += (_, _) => { if (_month.Checked) LoadReports(); };

        _filter = Theme.Row(_periodLabel, _week, _month,
            Theme.FieldLabel("Từ ngày"), _from, Theme.FieldLabel("Đến ngày"), _to,
            Theme.FieldLabel("Danh mục"), _category, Theme.FieldLabel("Kế hoạch"), _plan,
            Theme.PrimaryButton("Lọc", (_, _) => LoadReports()),
            Theme.SecondaryButton("Xóa lọc", (_, _) => ResetFilter()));
        foreach (var exporter in services.Exporters)
            _filter.Controls.Add(Theme.SecondaryButton($"Xuất {exporter.Name}", (_, _) => Export(exporter)));
        _filter.BackColor = Theme.Panel;
        _filter.Padding = new Padding(8, 6, 8, 6);

        BuildToday();
        BuildR1();
        BuildR2();
        BuildR3();
        _tabs.SelectedIndexChanged += (_, _) => OnTabChanged();

        Controls.Add(_tabs);
        Controls.Add(_filter);
        Controls.Add(Theme.Heading("Báo cáo").Also(l => l.Dock = DockStyle.Top));
    }

    public void SelectTab(int index)
    {
        if (_tabs.SelectedIndex == index)
            OnTabChanged();
        else
            _tabs.SelectedIndex = index;
    }

    public override void Reload()
    {
        _category.Fill(Services.Categories.List(Session).Select(c => new Choice(c.Category.Id, c.Category.Name)).Prepend(Choice.All));
        _plan.Fill(Services.Plans.List(Session).Select(p => new Choice(p.Id, p.Name)).Prepend(Choice.All));
        OnTabChanged();
    }

    private void OnTabChanged()
    {
        _filter.Visible = _tabs.SelectedIndex > 0;
        _periodLabel.Visible = _week.Visible = _month.Visible = _tabs.SelectedIndex == 1;
        if (_tabs.SelectedIndex == 0)
            LoadToday();
        else
            LoadReports();
    }

    private void ResetFilter()
    {
        var today = DateOnly.FromDateTime(Services.Clock.Now);
        _from.Value = new DateTime(today.Year, today.Month, 1).AddMonths(-2);
        _to.Value = today.ToDateTime(TimeOnly.MinValue);
        _category.SelectedIndex = _plan.SelectedIndex = 0;
        LoadReports();
    }

    private ReportFilter Filter() => new(DateOnly.FromDateTime(_from.Value), DateOnly.FromDateTime(_to.Value), _category.SelectedId(), _plan.SelectedId());

    private void BuildToday()
    {
        _upcoming.Column("Time", "Giờ", 40, numeric: true);
        _upcoming.Column("Habit", "Thói quen", 120);
        _upcoming.Column("Category", "Danh mục", 100);
        _upcoming.Column("Target", "Mục tiêu", 80, numeric: true);
        _upcoming.Column("Status", "Trạng thái", 80);
        _categories.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        _categories.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        _categories.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var progress = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top, BackColor = Theme.Panel };
        progress.Controls.AddRange([Theme.SectionTitle("Tiến độ thực hiện trong ngày"), _todaySummary, _todayBar, _categories]);
        var card = new BorderedPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Theme.Panel, Padding = new Padding(14, 10, 14, 10), Controls = { progress } };

        var upcomingTitle = Theme.SectionTitle("Lượt trong ngày");
        upcomingTitle.Dock = DockStyle.Top;
        upcomingTitle.Padding = new Padding(0, 12, 0, 4);
        var header = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Controls = { _todayTitle, _todayBonus } };
        _todayBonus.Margin = new Padding(16, 10, 0, 0);
        var page = new TabPage("Hôm nay") { BackColor = Theme.Surface, Padding = new Padding(12) };
        page.Controls.AddRange([_upcoming, upcomingTitle, card, header]);
        _tabs.TabPages.Add(page);
    }

    private void LoadToday()
    {
        TodayDashboard data = null!;
        IReadOnlyList<OccurrenceRecord> rows = [];
        if (!Guard.Run(() =>
            {
                data = Services.Reports.Today(Session);
                rows = Services.Reports.Search(Session, new OccurrenceFilter(data.Date, data.Date)).Rows;
            }))
            return;
        var now = Services.Clock.Now;
        var day = data.Date.ToDateTime(TimeOnly.MinValue);
        _todayTitle.Text = $"Hôm nay – {Theme.WeekdayName(day.DayOfWeek)} {Theme.Date(data.Date)}";
        _todayBonus.Text = $"Điểm thưởng hôm nay: {data.Overall.BonusPoints}";
        var upcoming = rows.Count(r => r.Occurrence.Status == OccurrenceStatus.Pending && r.Occurrence.DueAt > now);
        _todaySummary.Text = data.Overall.Due == 0
            ? $"Chưa có lượt nào đến hạn hôm nay • còn {upcoming} lượt sắp tới"
            : $"Hoàn thành: {data.Overall.Done}/{data.Overall.Due} lượt đã đến hạn ({data.Overall.RateText}) • còn {upcoming} lượt sắp tới";
        _todayBar.Value = data.Overall.Rate;

        _categories.SuspendLayout();
        _categories.Controls.Clear();
        _categories.RowStyles.Clear();
        var row = 0;
        foreach (var category in data.ByCategory)
        {
            var color = Theme.ColorOf(category.Color, Theme.Primary);
            var name = new Label { Text = category.CategoryName, AutoSize = true, Font = Theme.Label, ForeColor = color, Margin = new Padding(0, 4, 8, 4) };
            var bar = new ProgressLine { BarColor = color, Value = category.Stats.Rate, Width = 400, Margin = new Padding(0, 9, 12, 4) };
            var text = category.Stats.Due == 0 ? "Chưa đến hạn" : $"{category.Stats.Done}/{category.Stats.Due} • {category.Stats.RateText}";
            _categories.Controls.Add(name, 0, row);
            _categories.Controls.Add(bar, 1, row);
            _categories.Controls.Add(Theme.Hint(text), 2, row);
            row++;
        }
        _categories.ResumeLayout();

        _upcoming.Rows.Clear();
        foreach (var record in rows.OrderBy(r => r.Occurrence.DueAt))
        {
            var o = record.Occurrence;
            var state = o.Status == OccurrenceStatus.Pending && o.DueAt > now ? "Sắp tới" : o.Status.ToVietnamese();
            _upcoming.Rows.Add(Theme.Time(o.DueAt), record.HabitName, record.CategoryName, $"{Theme.Number(o.TargetSnapshot)} {record.Unit}", state);
        }
        Shell.UpdateStatus();
    }

    private void BuildR1()
    {
        _r1.Column("Period", "Kỳ", 160);
        _r1.Column("Due", "Đến hạn", 70, numeric: true);
        _r1.Column("Done", "Hoàn thành", 70, numeric: true);
        _r1.Column("Rate", "Tỷ lệ", 70, numeric: true);
        _r1.Column("Bonus", "Điểm thưởng", 70, numeric: true);
        _r1Chart.Format = v => $"{Theme.Number(Math.Round(v, 1))}%";
        AddReportTab("Kế hoạch & thực hiện", _r1, _r1Chart);
    }

    private void BuildR2()
    {
        _r2.Column("Habit", "Thói quen", 120);
        _r2.Column("Category", "Danh mục", 100);
        _r2.Column("Current", "Streak hiện tại", 80, numeric: true);
        _r2.Column("Longest", "Streak dài nhất", 80, numeric: true);
        _r2.Column("Ratio", "Hoàn thành / đến hạn", 100, numeric: true);
        _r2.Column("Rate", "Tỷ lệ", 70, numeric: true);
        AddReportTab("Duy trì thói quen", _r2, _r2Chart);
    }

    private void BuildR3()
    {
        _r3.Column("Date", "Ngày", 80, numeric: true);
        _r3.Column("Time", "Giờ", 50, numeric: true);
        _r3.Column("Habit", "Thói quen", 110);
        _r3.Column("Category", "Danh mục", 90);
        _r3.Column("Plan", "Kế hoạch", 130);
        _r3.Column("Target", "Mục tiêu", 70, numeric: true);
        _r3.Column("Actual", "Thực tế", 70, numeric: true);
        _r3.Column("Missing", "Còn thiếu", 70, numeric: true);
        _r3.Column("Status", "Trạng thái", 80);
        _r3Summary.Dock = DockStyle.Bottom;
        AddReportTab("Chưa hoàn thành", _r3, _r3Summary);
    }

    private void AddReportTab(string title, DataGridView grid, Control top)
    {
        var page = new TabPage(title) { BackColor = Theme.Surface, Padding = new Padding(12) };
        var gap = new Panel { Dock = DockStyle.Top, Height = 10 };
        page.Controls.Add(grid);
        if (top.Dock == DockStyle.Bottom)
            page.Controls.Add(top);
        else
        {
            page.Controls.Add(gap);
            page.Controls.Add(top);
        }
        _tabs.TabPages.Add(page);
    }

    private void LoadReports()
    {
        if (_tabs.SelectedIndex <= 0)
            return;
        var filter = Filter();
        switch (_tabs.SelectedIndex)
        {
            case 1:
                IReadOnlyList<PeriodRow> periods = [];
                if (!Guard.Run(() => periods = Services.Reports.PlanVsActual(Session, filter, _week.Checked ? ReportPeriod.Week : ReportPeriod.Month)))
                    return;
                _r1.Rows.Clear();
                foreach (var p in periods)
                    _r1.Rows.Add(p.Label, p.Stats.Due, p.Stats.Done, p.Stats.RateText, p.Stats.BonusPoints);
                var total = new CompletionStats(periods.Sum(p => p.Stats.Due), periods.Sum(p => p.Stats.Done), periods.Sum(p => p.Stats.BonusPoints));
                var index = _r1.Rows.Add("Tổng", total.Due, total.Done, total.RateText, total.BonusPoints);
                _r1.Rows[index].DefaultCellStyle.Font = Theme.Label;
                _r1.Rows[index].DefaultCellStyle.BackColor = Theme.Panel;
                _r1Chart.SetData(periods.Where(p => p.Stats.Rate.HasValue)
                    .Select(p => (_week.Checked ? p.Label.Split(' ')[0] : p.Label, new[] { p.Stats.Rate!.Value })).ToList());
                break;
            case 2:
                IReadOnlyList<RetentionRow> rows = [];
                if (!Guard.Run(() => rows = Services.Reports.Retention(Session, filter)))
                    return;
                _r2.Rows.Clear();
                foreach (var r in rows)
                    _r2.Rows.Add(r.HabitName, r.CategoryName, r.Streak.Current, r.Streak.Longest, $"{r.Stats.Done} / {r.Stats.Due}", r.Stats.RateText);
                _r2Chart.SetData(rows.Select(r => (r.HabitName, new decimal[] { r.Streak.Current, r.Streak.Longest })).ToList());
                break;
            case 3:
                IReadOnlyList<IncompleteRow> incomplete = [];
                if (!Guard.Run(() => incomplete = Services.Reports.Incomplete(Session, filter)))
                    return;
                _r3.Rows.Clear();
                foreach (var r in incomplete)
                {
                    var o = r.Record.Occurrence;
                    _r3.Rows.Add(Theme.Date(o.DueAt), Theme.Time(o.DueAt), r.Record.HabitName, r.Record.CategoryName, r.Record.PlanName,
                        Theme.Number(o.TargetSnapshot), o.ActualValue is { } a ? Theme.Number(a) : "–", Theme.Number(r.Missing), o.Status.ToVietnamese());
                }
                _r3Summary.Text = $"{incomplete.Count} lượt chưa hoàn thành • Bỏ lỡ {incomplete.Count(r => r.Record.Occurrence.Status == OccurrenceStatus.Missed)}" +
                                  $" • Còn chờ ghi bù {incomplete.Count(r => r.Record.Occurrence.Status == OccurrenceStatus.Pending)}";
                break;
        }
    }

    private void Export(IReportExporter exporter)
    {
        var (grid, title) = _tabs.SelectedIndex switch
        {
            1 => (_r1, "Báo cáo kế hoạch và thực hiện theo " + (_week.Checked ? "tuần" : "tháng")),
            2 => (_r2, "Báo cáo mức duy trì thói quen"),
            _ => (_r3, "Báo cáo lượt chưa hoàn thành"),
        };
        if (grid.Rows.Count == 0)
        {
            Guard.Show("Không có dữ liệu để xuất. Hãy chọn lại bộ lọc.", MessageBoxIcon.Information);
            return;
        }
        using var dialog = new SaveFileDialog { Filter = exporter.FileFilter, FileName = $"HabitFlow_{title.Split(' ').Last()}_{DateTime.Now:yyyyMMdd}" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        var subtitle = $"{Session.FullName} • Từ {_from.Value:dd/MM/yyyy} đến {_to.Value:dd/MM/yyyy} • Danh mục: {_category.Text} • Kế hoạch: {_plan.Text}";
        try
        {
            Cursor = Cursors.WaitCursor;
            exporter.Export(GridExport.ToTable(grid, title, subtitle), dialog.FileName);
            Guard.Show($"Đã xuất {exporter.Name}: {dialog.FileName}", MessageBoxIcon.Information);
        }
        catch (IOException ex)
        {
            Guard.Show($"Không ghi được tệp (có thể tệp đang mở ở chương trình khác).\n{ex.Message}", MessageBoxIcon.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            Guard.Show($"Không có quyền ghi vào thư mục đã chọn.\n{ex.Message}", MessageBoxIcon.Error);
        }
        finally { Cursor = Cursors.Default; }
    }
}

internal static class ControlExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
