using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>
/// F3 – Master–Detail: trái là danh sách kế hoạch, phải là thông tin kế hoạch + các thói quen và luật lặp.
/// Nút theo máy trạng thái BR08: Nháp → Kích hoạt (UC03) → Cập nhật (UC04) → Hoàn tất / Hủy.
/// Xem trước lịch và cảnh báo trùng giờ (BR02) chạy ngay khi đang nhập.
/// </summary>
public sealed class frm002_nv_lap_ke_hoach : ChildForm
{
    private static readonly DayOfWeek[] Week =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private readonly DataGridView _plans = Theme.Grid();
    private readonly ComboBox _statusFilter = Theme.Combo(140);

    private readonly TextBox _name = Theme.TextBox(280);
    private readonly DateTimePicker _start = Theme.DatePicker();
    private readonly DateTimePicker _end = Theme.DatePicker();
    private readonly Label _status = new() { AutoSize = true, Font = Theme.Label, Margin = new Padding(0, 6, 16, 0) };
    private readonly TextBox _note = Theme.TextBox(560);

    private readonly DataGridView _items = Theme.Grid();
    private readonly ComboBox _habit = Theme.Combo(180);
    private readonly NumericUpDown _target = Theme.Number(0.01m, 100000, 2);
    private readonly Label _unit = Theme.Hint("");
    private readonly DateTimePicker _time = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 80, Margin = new Padding(0, 2, 8, 2) };
    private readonly NumericUpDown _duration = Theme.Number(1, 1440);
    private readonly CheckBox _remind = new() { Text = "Nhắc trước", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
    private readonly NumericUpDown _remindMinutes = Theme.Number(0, 1440);
    private readonly RadioButton _byInterval = new() { Text = "Mỗi", AutoSize = true, Checked = true, Margin = new Padding(0, 6, 4, 0) };
    private readonly NumericUpDown _intervalValue = Theme.Number(0.5m, 1000, 1, 70);
    private readonly ComboBox _intervalUnit = Theme.Combo(90);
    private readonly RadioButton _byWeekday = new() { Text = "Theo thứ", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
    private readonly CheckBox[] _weekdays;
    private readonly RadioButton _byMonthDay = new() { Text = "Ngày", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
    private readonly NumericUpDown _monthDay = Theme.Number(1, 31, 0, 60);

    private readonly Label _conflict = new()
    {
        AutoSize = false, Dock = DockStyle.Top, Height = 34, BackColor = Theme.WarningSoft, ForeColor = Theme.Ink, Padding = new Padding(8, 0, 8, 0),
        TextAlign = ContentAlignment.MiddleLeft, Visible = false, Font = Theme.Label,
    };
    private readonly Label _preview = Theme.Hint("");
    private readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 500 };

    private readonly Button _saveDraft, _activate, _update, _complete, _cancel, _addItem, _removeItem;
    private readonly List<PlanHabitInput> _inputs = [];
    private Dictionary<int, Habit> _habits = [];
    private IReadOnlyList<Plan> _allPlans = [];
    private int? _planId;
    private PlanStatus? _planStatus;
    private bool _loading;

    public frm002_nv_lap_ke_hoach(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("Name", _name).Field("EndDate", _end).Field("StartDate", _start).Field("Note", _note)
            .Field("TargetValue", _target).Field("DurationMinutes", _duration).Field("ReminderMinutesBefore", _remindMinutes)
            .Field("Value", _intervalValue).Field("IntervalValue", _intervalValue).Field("IntervalUnit", _intervalUnit)
            .Field("Weekdays", _byWeekday).Field("MonthDay", _monthDay).Field("Day", _monthDay).Field("Habits", _items);
        _weekdays = Week.Select(d => new CheckBox { Text = d.ToVietnameseShort(), AutoSize = true, Tag = d, Margin = new Padding(0, 6, 4, 0) }).ToArray();
        _intervalUnit.Items.AddRange(Enum.GetValues<IntervalUnit>().Select(u => (object)u.ToVietnamese()).ToArray());
        _intervalUnit.SelectedIndex = (int)IntervalUnit.Day;
        _statusFilter.Items.AddRange(["Tất cả", .. Enum.GetValues<PlanStatus>().Select(s => s.ToVietnamese())]);
        _statusFilter.SelectedIndex = 0;
        _statusFilter.SelectedIndexChanged += (_, _) => FillPlanList();
        _time.Value = DateTime.Today.AddHours(6);
        // Ba nút chọn kiểu lặp nằm ở các panel khác nhau nên tự loại trừ nhau bằng tay.
        foreach (var radio in new[] { _byInterval, _byWeekday, _byMonthDay })
            radio.CheckedChanged += (_, _) =>
            {
                if (!radio.Checked) return;
                foreach (var other in new[] { _byInterval, _byWeekday, _byMonthDay })
                    if (other != radio) other.Checked = false;
            };
        _duration.Value = 30;

        // Trái: danh sách kế hoạch.
        _plans.Column("Name", "Kế hoạch", 140);
        _plans.Column("Period", "Thời gian", 120);
        _plans.Column("Status", "Trạng thái", 80);
        _plans.SelectionChanged += (_, _) => { if (!_loading && _plans.CurrentRow?.Tag is int id && id != _planId) LoadPlan(id); };
        var left = new Panel { Dock = DockStyle.Left, Width = 400, Padding = new Padding(0, 0, 12, 0) };
        left.Controls.Add(_plans);
        left.Controls.Add(Theme.Row(Theme.FieldLabel("Lọc trạng thái"), _statusFilter, Theme.SecondaryButton("Kế hoạch mới", (_, _) => NewPlan())));

        // Phải trên: thông tin kế hoạch.
        var info = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top, BackColor = Theme.Panel, Padding = new Padding(10, 6, 10, 6) };
        info.Controls.Add(Theme.SectionTitle("Thông tin kế hoạch"));
        info.Controls.Add(Theme.Row(Theme.FieldLabel("Tên kế hoạch"), _name, Theme.FieldLabel("Từ ngày"), _start, Theme.FieldLabel("Đến ngày"), _end,
            Theme.FieldLabel("Trạng thái:"), _status));
        info.Controls.Add(Theme.Row(Theme.FieldLabel("Ghi chú"), _note));

        // Phải giữa: các thói quen trong kế hoạch.
        _items.Column("Habit", "Thói quen", 110);
        _items.Column("Target", "Mục tiêu", 60, numeric: true);
        _items.Column("Unit", "Đơn vị", 55);
        _items.Column("Rule", "Lịch lặp", 120);
        _items.Column("Time", "Giờ bắt đầu", 65, numeric: true);
        _items.Column("Duration", "Thời lượng", 70, numeric: true);
        _items.Column("Remind", "Nhắc trước", 70, numeric: true);
        _items.SelectionChanged += (_, _) => { if (!_loading) EditSelectedItem(); };

        // Phải dưới: chi tiết thói quen đang chọn.
        _addItem = Theme.PrimaryButton("Thêm / sửa dòng", (_, _) => AddOrReplaceItem());
        _removeItem = Theme.SecondaryButton("Bỏ khỏi kế hoạch", (_, _) => RemoveItem());
        _habit.SelectedIndexChanged += (_, _) => OnHabitChanged();
        var detail = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Bottom, BackColor = Theme.Panel, Padding = new Padding(10, 6, 10, 6) };
        detail.Controls.Add(Theme.SectionTitle("Chi tiết thói quen đang chọn"));
        detail.Controls.Add(Theme.Row(Theme.FieldLabel("Thói quen"), _habit, Theme.FieldLabel("Mục tiêu"), _target, _unit,
            Theme.FieldLabel("Giờ bắt đầu"), _time, Theme.FieldLabel("Thời lượng"), _duration, Theme.Hint("phút"), _remind, _remindMinutes, Theme.Hint("phút")));
        var weekdayRow = Theme.Row([_byWeekday, .. _weekdays]);
        detail.Controls.Add(Theme.Row(Theme.FieldLabel("Lịch lặp"), _byInterval, _intervalValue, _intervalUnit, Spacer(), weekdayRow, Spacer(), _byMonthDay, _monthDay, Theme.Hint("hằng tháng")));
        detail.Controls.Add(Theme.Row(_addItem, _removeItem));

        // Nút chuyển trạng thái.
        _saveDraft = Theme.SecondaryButton("Lưu nháp", (_, _) => SaveDraft());
        _activate = Theme.PrimaryButton("Kích hoạt", (_, _) => ActivatePlan());
        _update = Theme.PrimaryButton("Cập nhật", (_, _) => UpdateActive());
        _complete = Theme.SecondaryButton("Hoàn tất", (_, _) => ClosePlan(complete: true));
        _cancel = Theme.DangerButton("Hủy kế hoạch", (_, _) => ClosePlan(complete: false));
        var actions = Theme.Row(_saveDraft, _activate, _update, _complete, _cancel);
        actions.Dock = DockStyle.Bottom;
        _preview.Dock = DockStyle.Bottom;

        var itemsTitle = Theme.SectionTitle("Thói quen trong kế hoạch").Also(l => { l.Dock = DockStyle.Top; l.Padding = new Padding(0, 8, 0, 0); });
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.AddRange([_items, itemsTitle, _conflict, info, detail, _preview, actions]);

        Controls.Add(right);
        Controls.Add(left);
        Controls.Add(Theme.Heading("Lập kế hoạch").Also(l => l.Dock = DockStyle.Top));

        foreach (var control in new Control[] { _name, _start, _end, _target, _time, _duration, _remindMinutes, _intervalValue, _monthDay, _intervalUnit, _remind, _byInterval, _byWeekday, _byMonthDay }.Concat(_weekdays))
            Watch(control);
        _previewTimer.Tick += (_, _) => { _previewTimer.Stop(); RefreshPreview(); };
        Disposed += (_, _) => _previewTimer.Dispose();
    }

    private static Control Spacer() => new Panel { Width = 16, Height = 1, Margin = Padding.Empty };

    private void Watch(Control control)
    {
        EventHandler changed = (_, _) => { if (!_loading) { _previewTimer.Stop(); _previewTimer.Start(); } };
        switch (control)
        {
            case NumericUpDown n: n.ValueChanged += changed; break;
            case DateTimePicker d: d.ValueChanged += changed; break;
            case ComboBox c: c.SelectedIndexChanged += changed; break;
            case CheckBox c: c.CheckedChanged += changed; break;
            case RadioButton r: r.CheckedChanged += changed; break;
            default: control.TextChanged += changed; break;
        }
    }

    public override void Reload()
    {
        if (!Guard.Run(() =>
            {
                _habits = Services.Habits.List(Session).ToDictionary(h => h.Id);
                _allPlans = Services.Plans.List(Session);
            }))
            return;
        FillPlanList();
        if (_planId is int id && _allPlans.Any(p => p.Id == id))
            LoadPlan(id);
        else if (_allPlans.FirstOrDefault(p => p.Status == PlanStatus.Active) is { } active)
            LoadPlan(active.Id);
        else
            NewPlan();
    }

    private void FillPlanList()
    {
        _loading = true;
        _plans.Rows.Clear();
        var filter = _statusFilter.SelectedIndex <= 0 ? (PlanStatus?)null : (PlanStatus)(_statusFilter.SelectedIndex - 1);
        foreach (var plan in _allPlans.Where(p => filter is null || p.Status == filter).OrderByDescending(p => p.StartDate))
        {
            var index = _plans.Rows.Add(plan.Name, $"{plan.StartDate:dd/MM/yy}–{plan.EndDate:dd/MM/yy}", plan.Status.ToVietnamese());
            _plans.Rows[index].Tag = plan.Id;
            if (plan.Id == _planId)
                _plans.CurrentCell = _plans.Rows[index].Cells[0];
        }
        if (_planId is null)
            _plans.ClearSelection();
        _loading = false;
    }

    private void NewPlan()
    {
        _loading = true;
        _planId = null;
        _planStatus = null;
        var today = DateOnly.FromDateTime(Services.Clock.Now);
        _name.Text = "";
        _note.Text = "";
        _start.Value = today.ToDateTime(TimeOnly.MinValue);
        _end.Value = today.AddDays(29).ToDateTime(TimeOnly.MinValue);
        _inputs.Clear();
        _plans.ClearSelection();
        _loading = false;
        FillHabitCombo();
        RenderItems();
        ApplyState();
        _name.Focus();
    }

    private void LoadPlan(int planId)
    {
        Plan plan = null!;
        if (!Guard.Run(() => plan = Services.Plans.Get(Session, planId)))
            return;
        _loading = true;
        _planId = plan.Id;
        _planStatus = plan.Status;
        _name.Text = plan.Name;
        _note.Text = plan.Note ?? "";
        _start.Value = plan.StartDate.ToDateTime(TimeOnly.MinValue);
        _end.Value = plan.EndDate.ToDateTime(TimeOnly.MinValue);
        _inputs.Clear();
        _inputs.AddRange(plan.Habits.Select(h => new PlanHabitInput(h.HabitId, h.TargetValue, h.Rule.ToSpec(), h.StartTime, h.DurationMinutes, h.ReminderMinutesBefore)));
        _loading = false;
        FillHabitCombo();
        RenderItems();
        ApplyState();
    }

    private void FillHabitCombo()
    {
        // Thói quen đã lưu trữ không được thêm mới, nhưng vẫn hiện nếu kế hoạch đã có.
        var used = _inputs.Select(i => i.HabitId).ToHashSet();
        _habit.Fill(_habits.Values.Where(h => !h.IsArchived || used.Contains(h.Id)).OrderBy(h => h.Name, StringComparer.Create(Domain.Text.Vietnamese, true))
            .Select(h => new Choice(h.Id, h.Name)));
    }

    private string Describe(RecurrenceSpec spec)
    {
        try { return Services.Rules.Create(spec).Describe(); }
        catch (HabitFlowException) { return spec.Kind; }
    }

    private void RenderItems(int? select = null)
    {
        _loading = true;
        _items.Rows.Clear();
        foreach (var input in _inputs)
        {
            var habit = _habits.GetValueOrDefault(input.HabitId);
            var index = _items.Rows.Add(habit?.Name ?? $"#{input.HabitId}", Theme.Number(input.TargetValue), habit?.Unit ?? "", Describe(input.Recurrence),
                input.StartTime.ToString("HH:mm"), input.DurationMinutes, input.ReminderMinutesBefore?.ToString() ?? "–");
            _items.Rows[index].Tag = input.HabitId;
            if (input.HabitId == select)
                _items.CurrentCell = _items.Rows[index].Cells[0];
        }
        _loading = false;
        if (select is null && _items.Rows.Count > 0)
            _items.CurrentCell = _items.Rows[0].Cells[0];
        EditSelectedItem();
        RefreshPreview();
    }

    private void EditSelectedItem()
    {
        var input = _items.CurrentRow?.Tag is int id ? _inputs.FirstOrDefault(i => i.HabitId == id) : null;
        if (input is null)
            return;
        _loading = true;
        _habit.Fill(_habit.Items.Cast<Choice>().ToList(), input.HabitId);
        _target.Value = Math.Clamp(input.TargetValue, _target.Minimum, _target.Maximum);
        _unit.Text = _habits.GetValueOrDefault(input.HabitId)?.Unit ?? "";
        _time.Value = DateTime.Today.Add(input.StartTime.ToTimeSpan());
        _duration.Value = input.DurationMinutes;
        _remind.Checked = input.ReminderMinutesBefore.HasValue;
        _remindMinutes.Value = input.ReminderMinutesBefore ?? 10;
        var spec = input.Recurrence;
        _byInterval.Checked = spec.Kind == IntervalRecurrence.KindKey;
        _byWeekday.Checked = spec.Kind == WeekdayRecurrence.KindKey;
        _byMonthDay.Checked = spec.Kind == MonthlyDayRecurrence.KindKey;
        _intervalValue.Value = Math.Clamp(spec.IntervalValue ?? 1, _intervalValue.Minimum, _intervalValue.Maximum);
        if (spec.IntervalUnit is { } unit)
            _intervalUnit.SelectedIndex = (int)unit;
        foreach (var box in _weekdays)
            box.Checked = spec.Weekdays?.Contains((DayOfWeek)box.Tag!) == true;
        if (spec.MonthDay is { } day)
            _monthDay.Value = day;
        _loading = false;
    }

    private void OnHabitChanged()
    {
        if (_loading || _habit.SelectedId() is not int id || !_habits.TryGetValue(id, out var habit))
            return;
        _unit.Text = habit.Unit;
        if (_inputs.All(i => i.HabitId != id))
            _target.Value = Math.Clamp(habit.DefaultTarget, _target.Minimum, _target.Maximum);
    }

    private PlanHabitInput? EditorInput()
    {
        if (_habit.SelectedId() is not int habitId)
        {
            Guard.Show("Hãy chọn thói quen. Nếu chưa có, hãy tạo ở Danh mục & thói quen.", MessageBoxIcon.Warning);
            return null;
        }
        RecurrenceSpec spec = _byWeekday.Checked
            ? new RecurrenceSpec(WeekdayRecurrence.KindKey, Weekdays: _weekdays.Where(b => b.Checked).Select(b => (DayOfWeek)b.Tag!).ToList())
            : _byMonthDay.Checked
                ? new RecurrenceSpec(MonthlyDayRecurrence.KindKey, MonthDay: (int)_monthDay.Value)
                : new RecurrenceSpec(IntervalRecurrence.KindKey, _intervalValue.Value, (IntervalUnit)_intervalUnit.SelectedIndex);
        return new PlanHabitInput(habitId, _target.Value, spec, TimeOnly.FromDateTime(_time.Value), (int)_duration.Value,
            _remind.Checked ? (int)_remindMinutes.Value : null);
    }

    private void AddOrReplaceItem()
    {
        if (EditorInput() is not { } input)
            return;
        // Kiểm luật lặp ngay khi thêm để lỗi gắn vào đúng ô nhập.
        if (!Guard.Run(() => Services.Rules.Create(input.Recurrence)))
            return;
        var index = _inputs.FindIndex(i => i.HabitId == input.HabitId);
        if (index >= 0)
            _inputs[index] = input;
        else
            _inputs.Add(input);
        RenderItems(input.HabitId);
    }

    private void RemoveItem()
    {
        if (_items.CurrentRow?.Tag is not int id)
            return;
        _inputs.RemoveAll(i => i.HabitId == id);
        RenderItems();
    }

    private PlanInput CurrentInput() => new(_planId, _name.Text, DateOnly.FromDateTime(_start.Value), DateOnly.FromDateTime(_end.Value), _note.Text, _inputs.ToList());

    private void RefreshPreview()
    {
        _conflict.Visible = false;
        if (_planStatus is PlanStatus.Completed or PlanStatus.Cancelled || _inputs.Count == 0)
        {
            _preview.Text = _inputs.Count == 0 ? "Chưa có thói quen nào trong kế hoạch." : "";
            return;
        }
        try
        {
            var preview = Services.Plans.Preview(Session, CurrentInput());
            var first = string.Join(", ", preview.FirstOccurrences.Take(3).Select(d => d.ToString("dd/MM HH:mm")));
            _preview.Text = $"Xem trước: {preview.OccurrenceCount} lượt từ hôm nay • {first}{(preview.OccurrenceCount > 3 ? " …" : "")}";
            if (preview.ConflictMessage is { } message)
            {
                _conflict.Text = $"⚠ Trùng khung giờ: {message} Hãy đổi giờ hoặc lịch lặp.";
                _conflict.Visible = true;
            }
        }
        catch (HabitFlowException ex)
        {
            _preview.Text = "Chưa xem trước được: " + ex.Message;
        }
    }

    private void ApplyState()
    {
        var editable = _planStatus is null or PlanStatus.Draft or PlanStatus.Active;
        _status.Text = _planStatus?.ToVietnamese() ?? "Mới (chưa lưu)";
        _status.ForeColor = _planStatus switch
        {
            PlanStatus.Active => Theme.Success,
            PlanStatus.Cancelled => Theme.Danger,
            _ => Theme.Muted,
        };
        _name.ReadOnly = _note.ReadOnly = !editable;
        _start.Enabled = _end.Enabled = _planStatus is null or PlanStatus.Draft;
        foreach (var control in new Control[] { _habit, _target, _time, _duration, _remind, _remindMinutes, _byInterval, _intervalValue, _intervalUnit, _byWeekday, _byMonthDay, _monthDay, _addItem, _removeItem }.Concat(_weekdays))
            control.Enabled = editable;
        _saveDraft.Visible = _activate.Visible = _planStatus is null or PlanStatus.Draft;
        _update.Visible = _complete.Visible = _planStatus == PlanStatus.Active;
        _cancel.Visible = _planStatus is PlanStatus.Draft or PlanStatus.Active;
    }

    private void AfterChange(int? planId)
    {
        _planId = planId;
        Reload();
        Shell.UpdateStatus();
    }

    private void SaveDraft()
    {
        var id = 0;
        if (Guard.Run(() => id = Services.Plans.SaveDraft(Session, CurrentInput()), "Đã lưu kế hoạch nháp."))
            AfterChange(id);
    }

    private void ActivatePlan()
    {
        if (!Guard.Confirm($"Kích hoạt kế hoạch \"{_name.Text}\"? Hệ thống sẽ sinh lịch thực hiện từ hôm nay; sau đó không đổi được thời gian kế hoạch."))
            return;
        var id = 0;
        if (Guard.Run(() => id = Services.Plans.SaveDraft(Session, CurrentInput())))
        {
            _planId = id; // Bản nháp đã lưu dù kích hoạt có bị từ chối (ví dụ trùng lịch).
            if (Guard.Run(() => Services.Plans.Activate(Session, id), "Đã kích hoạt kế hoạch và sinh lịch thực hiện."))
                AfterChange(id);
            else
                Reload();
        }
    }

    private void UpdateActive()
    {
        if (Guard.Confirm("Cập nhật kế hoạch đang chạy? Lượt đã ghi nhận và lượt quá khứ được giữ nguyên; các lượt tương lai chưa ghi sẽ được sinh lại."))
            if (Guard.Run(() => Services.Plans.UpdateActive(Session, CurrentInput()), "Đã cập nhật kế hoạch."))
                AfterChange(_planId);
    }

    private void ClosePlan(bool complete)
    {
        if (_planId is not int id)
            return;
        var question = complete
            ? "Hoàn tất kế hoạch? Các lượt tương lai chưa ghi sẽ bị xóa; lịch sử giữ nguyên."
            : "Hủy kế hoạch? Các lượt tương lai chưa ghi sẽ bị xóa; lịch sử giữ nguyên. Không thể hoàn tác.";
        if (!Guard.Confirm(question))
            return;
        if (Guard.Run(() => { if (complete) Services.Plans.Complete(Session, id); else Services.Plans.Cancel(Session, id); },
                complete ? "Đã hoàn tất kế hoạch." : "Đã hủy kế hoạch."))
            AfterChange(id);
    }
}
