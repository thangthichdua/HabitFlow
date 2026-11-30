using System.Globalization;
using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F4.4 – lịch biểu dạng thời khóa biểu tuần / tháng (bổ sung ở D1). Nhấp đúp một lượt để mở nhật ký ghi kết quả.</summary>
public sealed class frm008_nv_lich_bieu : ChildForm
{
    private readonly ScheduleView _view = new() { Dock = DockStyle.Fill };
    private readonly RadioButton _week = new() { Text = "Tuần", AutoSize = true, Checked = true, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 0, 2) };
    private readonly RadioButton _month = new() { Text = "Tháng", AutoSize = true, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 16, 2) };
    private readonly ComboBox _category = Theme.Combo(150);
    private readonly Label _period = new() { AutoSize = true, Font = Theme.Title, ForeColor = Theme.Primary, Margin = new Padding(8, 6, 8, 0), MinimumSize = new Size(150, 0), TextAlign = ContentAlignment.MiddleCenter };
    private readonly DataGridView _detail = Theme.Grid();
    private readonly Label _detailTitle = Theme.SectionTitle("");
    private readonly Panel _detailPanel = new() { Dock = DockStyle.Right, Width = 440, Padding = new Padding(12, 0, 0, 0), Visible = false };
    private DateOnly _anchor;
    private IReadOnlyList<OccurrenceRecord> _records = [];

    public frm008_nv_lich_bieu(AppServices services, frmMain shell) : base(services, shell)
    {
        _anchor = DateOnly.FromDateTime(services.Clock.Now);
        foreach (var radio in new[] { _week, _month })
        {
            radio.FlatAppearance.CheckedBackColor = Theme.Primary;
            radio.FlatAppearance.BorderColor = Theme.Border;
            radio.Padding = new Padding(10, 0, 10, 0);
            radio.CheckedChanged += (_, _) =>
            {
                radio.ForeColor = radio.Checked ? Color.White : Theme.Primary;
                if (radio.Checked)
                    LoadData();
            };
        }
        _week.ForeColor = Color.White;
        _month.ForeColor = Theme.Primary;
        _category.SelectedIndexChanged += (_, _) => LoadData();

        var legend = Theme.Hint("✔ Hoàn thành   ✘ Bỏ lỡ   ◷ Chờ   ★ có thưởng");
        legend.Margin = new Padding(8, 8, 16, 0);
        var toolbar = Theme.Row(_week, _month, Theme.FieldLabel("Danh mục"), _category, legend,
            Theme.SecondaryButton("‹", (_, _) => Shift(-1)), _period, Theme.SecondaryButton("›", (_, _) => Shift(1)),
            Theme.SecondaryButton("Hôm nay", (_, _) => { _anchor = DateOnly.FromDateTime(Services.Clock.Now); LoadData(); }));

        _detail.Column("Time", "Giờ", 95, numeric: true);
        _detail.Column("Habit", "Thói quen", 120);
        _detail.Column("Result", "Kết quả", 100, numeric: true);
        _detail.Column("Status", "Trạng thái", 80);
        _detail.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && _detail.Rows[e.RowIndex].Tag is OccurrenceRecord r) Activate(r); };
        _detailPanel.Controls.Add(_detail);
        _detailPanel.Controls.Add(_detailTitle.Also(t => t.Dock = DockStyle.Top));

        _view.DaySelected += (_, day) => ShowDay(day);
        _view.OccurrenceActivated += (_, record) => Activate(record);

        Controls.Add(_view);
        Controls.Add(_detailPanel);
        Controls.Add(toolbar);
        Controls.Add(Theme.Heading("Lịch biểu").Also(l => l.Dock = DockStyle.Top));
    }

    private ScheduleMode Mode => _week.Checked ? ScheduleMode.Week : ScheduleMode.Month;

    public override void Reload()
    {
        _category.Fill(Services.Categories.List(Session).Select(c => new Choice(c.Category.Id, c.Category.Name)).Prepend(Choice.All));
        LoadData();
    }

    private void Shift(int step)
    {
        _anchor = Mode == ScheduleMode.Week ? _anchor.AddDays(7 * step) : _anchor.AddMonths(step);
        LoadData();
    }

    private void LoadData()
    {
        var mode = Mode;
        var anchor = mode == ScheduleMode.Month ? new DateOnly(_anchor.Year, _anchor.Month, 1) : _anchor;
        var (from, to) = mode == ScheduleMode.Week
            ? (ScheduleView.WeekStart(anchor), ScheduleView.WeekStart(anchor).AddDays(6))
            : (ScheduleView.WeekStart(anchor), ScheduleView.WeekStart(anchor).AddDays(41));
        OccurrenceSearchResult result = null!;
        if (!Guard.Run(() => result = Services.Reports.Search(Session, new OccurrenceFilter(from, to, _category.SelectedId()))))
            return;
        _records = result.Rows;
        var now = Services.Clock.Now;
        _view.Today = DateOnly.FromDateTime(now);
        _view.Now = now;
        _view.Show(mode, mode == ScheduleMode.Month && _anchor.Month == anchor.Month ? _anchor : anchor, _records);
        var monday = from.ToDateTime(TimeOnly.MinValue);
        _period.Text = mode == ScheduleMode.Week
            ? $"W{ISOWeek.GetWeekOfYear(monday)} – {ISOWeek.GetYear(monday)} ({from:dd/MM}–{to:dd/MM})"
            : $"Tháng {anchor.Month}, {anchor.Year}";
        _detailPanel.Visible = mode == ScheduleMode.Month;
        if (mode == ScheduleMode.Month && _view.SelectedDay is { } day)
            ShowDay(day);
    }

    private void ShowDay(DateOnly day)
    {
        _detailTitle.Text = $"Thông tin chi tiết – {Theme.Date(day)}";
        _detail.Rows.Clear();
        foreach (var r in _records.Where(r => r.Occurrence.DueDate == day).OrderBy(r => r.Occurrence.DueAt))
        {
            var o = r.Occurrence;
            var result = $"{(o.ActualValue is { } a ? Theme.Number(a) : "–")} / {Theme.Number(o.TargetSnapshot)} {r.Unit}";
            var index = _detail.Rows.Add($"{o.DueAt:HH:mm}–{r.EndsAt:HH:mm}", r.HabitName, result,
                o.Status.ToVietnamese() + (o.BonusPoints > 0 ? " ★" : ""));
            _detail.Rows[index].Tag = r;
            _detail.Rows[index].Cells["Status"].Style.ForeColor = o.Status switch
            {
                OccurrenceStatus.Done => Theme.Success,
                OccurrenceStatus.Missed => Theme.Danger,
                _ => Theme.Muted,
            };
        }
    }

    /// <summary>Nhấp đúp: lượt còn trong hạn ghi (hôm nay hoặc ghi bù 2 ngày) → mở nhật ký hôm nay.</summary>
    private void Activate(OccurrenceRecord record)
    {
        var today = DateOnly.FromDateTime(Services.Clock.Now);
        var o = record.Occurrence;
        if (o.DueDate > today)
            Guard.Show("Chưa đến ngày thực hiện lượt này, chưa ghi được kết quả (BR04).", MessageBoxIcon.Information);
        else if (o.DueDate < today.AddDays(-HabitOccurrence.CatchUpDays) || record.PlanStatus is PlanStatus.Cancelled or PlanStatus.Draft)
            Guard.Show("Lượt này đã quá hạn ghi bù hoặc thuộc kế hoạch không còn nhận kết quả. Bạn có thể xem lại ở Tra cứu lịch & lịch sử.", MessageBoxIcon.Information);
        else
            Shell.OpenJournal();
    }
}
