using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F4.2 – tra cứu lịch và lịch sử thực hiện theo nhiều tiêu chí (một truy vấn JOIN ở DAL).</summary>
public sealed class frm004_nv_tra_cuu_lich : ChildForm
{
    private readonly DateTimePicker _from = Theme.DatePicker();
    private readonly DateTimePicker _to = Theme.DatePicker();
    private readonly ComboBox _category = Theme.Combo(140);
    private readonly ComboBox _habit = Theme.Combo(150);
    private readonly ComboBox _plan = Theme.Combo(180);
    private readonly ComboBox _status = Theme.Combo(110);
    private readonly DataGridView _grid = Theme.Grid();
    private readonly Label _summary = new() { AutoSize = true, Font = Theme.Label, ForeColor = Theme.Ink, Dock = DockStyle.Bottom, Padding = new Padding(0, 8, 0, 0) };

    public frm004_nv_tra_cuu_lich(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("To", _to);
        _status.Items.AddRange(["Tất cả", .. Enum.GetValues<OccurrenceStatus>().Select(s => s.ToVietnamese())]);
        ResetDates();

        var filter = Theme.Row(Theme.FieldLabel("Từ ngày"), _from, Theme.FieldLabel("Đến ngày"), _to, Theme.FieldLabel("Danh mục"), _category,
            Theme.FieldLabel("Thói quen"), _habit, Theme.FieldLabel("Kế hoạch"), _plan, Theme.FieldLabel("Trạng thái"), _status,
            Theme.PrimaryButton("Lọc", (_, _) => Search()), Theme.SecondaryButton("Xóa lọc", (_, _) => Reset()));
        filter.BackColor = Theme.Panel;
        filter.Padding = new Padding(8, 6, 8, 6);

        _grid.Column("Date", "Ngày", 80, numeric: true);
        _grid.Column("Time", "Giờ", 45, numeric: true);
        _grid.Column("Habit", "Thói quen", 110);
        _grid.Column("Category", "Danh mục", 90);
        _grid.Column("Plan", "Kế hoạch", 130);
        _grid.Column("Target", "Mục tiêu", 60, numeric: true);
        _grid.Column("Actual", "Thực tế", 60, numeric: true);
        _grid.Column("Missing", "Còn thiếu", 60, numeric: true);
        _grid.Column("Status", "Trạng thái", 80);
        _grid.Column("Bonus", "Thưởng", 50, numeric: true);

        Controls.Add(_grid);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        Controls.Add(filter);
        Controls.Add(_summary);
        Controls.Add(Theme.Heading("Tra cứu lịch & lịch sử").Also(l => l.Dock = DockStyle.Top));
    }

    private void ResetDates()
    {
        var today = DateOnly.FromDateTime(Services.Clock.Now);
        _from.Value = new DateTime(today.Year, today.Month, 1);
        _to.Value = today.ToDateTime(TimeOnly.MinValue);
    }

    public override void Reload()
    {
        if (!Guard.Run(() =>
            {
                _category.Fill(Services.Categories.List(Session).Select(c => new Choice(c.Category.Id, c.Category.Name)).Prepend(Choice.All));
                _habit.Fill(Services.Habits.List(Session).Select(h => new Choice(h.Id, h.Name)).Prepend(Choice.All));
                _plan.Fill(Services.Plans.List(Session).Select(p => new Choice(p.Id, p.Name)).Prepend(Choice.All));
            }))
            return;
        if (_status.SelectedIndex < 0)
            _status.SelectedIndex = 0;
        Search();
    }

    private void Reset()
    {
        ResetDates();
        _category.SelectedIndex = _habit.SelectedIndex = _plan.SelectedIndex = _status.SelectedIndex = 0;
        Search();
    }

    private void Search()
    {
        var status = _status.SelectedIndex <= 0 ? (OccurrenceStatus?)null : (OccurrenceStatus)(_status.SelectedIndex - 1);
        var filter = new OccurrenceFilter(DateOnly.FromDateTime(_from.Value), DateOnly.FromDateTime(_to.Value),
            _category.SelectedId(), _habit.SelectedId(), _plan.SelectedId(), status);
        OccurrenceSearchResult result = null!;
        if (!Guard.Run(() => result = Services.Reports.Search(Session, filter)))
            return;
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        var now = Services.Clock.Now;
        foreach (var r in result.Rows.OrderBy(r => r.Occurrence.DueAt))
        {
            var o = r.Occurrence;
            var missing = o.Status == OccurrenceStatus.Done || o.DueAt > now ? "" : Theme.Number(Math.Max(0, o.TargetSnapshot - (o.ActualValue ?? 0)));
            var index = _grid.Rows.Add(Theme.Date(o.DueAt), Theme.Time(o.DueAt), r.HabitName, r.CategoryName, r.PlanName, Theme.Number(o.TargetSnapshot),
                o.ActualValue is { } a ? Theme.Number(a) : "–", missing, o.Status.ToVietnamese(), o.BonusPoints);
            _grid.Rows[index].Cells["Status"].Style.ForeColor = o.Status switch
            {
                OccurrenceStatus.Done => Theme.Success,
                OccurrenceStatus.Missed => Theme.Danger,
                _ => Theme.Muted,
            };
        }
        _grid.ResumeLayout();
        var rows = result.Rows;
        _summary.Text = $"{rows.Count} lượt • Hoàn thành {rows.Count(r => r.Occurrence.Status == OccurrenceStatus.Done)}" +
                        $" • Bỏ lỡ {rows.Count(r => r.Occurrence.Status == OccurrenceStatus.Missed)}" +
                        $" • Chờ {rows.Count(r => r.Occurrence.Status == OccurrenceStatus.Pending)}" +
                        $" • Tỷ lệ {result.Stats.RateText} • Điểm thưởng {result.Stats.BonusPoints}";
    }
}
