using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Dialogs;

/// <summary>
/// Thêm / sửa thói quen (F2.2): biểu tượng, tên, mô tả, danh mục (tạo nhanh được), đơn vị, mục tiêu mặc định;
/// và (tùy chọn) đặt lịch ngay trong một mục tiêu Nháp/Đang chạy – lưu qua PlanService.ScheduleHabit (UC04 nếu đang chạy).
/// </summary>
public sealed class dlg001_thoi_quen : ModalForm
{
    private const int NewCategory = -1;
    private readonly AppServices _services;
    private readonly frmMain _shell;
    private readonly Habit? _habit;
    private readonly Guard _guard;
    private readonly IconPicker _icon = new();
    private readonly TextField _name = new("Tên thói quen", "vd. Chạy bộ buổi sáng");
    private readonly SelectField _category = new("Danh mục");
    private readonly TextField _description = new("Mô tả (không bắt buộc)", "Vì sao thói quen này quan trọng với bạn?");
    private readonly TextField _unit = new("Đơn vị đo", "phút, trang, ly, km…");
    private readonly NumberField _defaultTarget = new("Mục tiêu mặc định mỗi lượt");
    private readonly Switch _scheduled = new();
    private readonly SelectField _goal = new("Mục tiêu chứa lịch");
    private readonly ScheduleEditor _schedule = new();
    private readonly Banner _goalNote = new("");
    private readonly Stack _scheduleBox = new() { BackColor = Theme.Surface, Gap = Theme.S(6) };
    private IReadOnlyList<CategorySummary> _categories = [];
    private IReadOnlyList<Plan> _goals = [];
    private int? _scheduledIn;
    private int? _savedId; // thói quen mới đã lưu nhưng lịch bị từ chối: lần lưu sau là cập nhật, không tạo lại

    public dlg001_thoi_quen(AppServices services, frmMain shell, int? habitId)
        : base(habitId is null ? "Thói quen mới" : "Chỉnh sửa thói quen", "Một thói quen nhỏ, lặp lại đều đặn, tạo nên thay đổi lớn.", 680, 820)
    {
        _services = services;
        _shell = shell;
        _guard = new Guard(this).Field("Name", _name).Field("Unit", _unit).Field("DefaultTarget", _defaultTarget)
            .Field("Description", _description).Field("CategoryId", _category).Field("Icon", _name);
        _schedule.Bind(_guard);
        var session = shell.Session;
        _categories = services.Categories.List(session);
        _goals = services.Plans.List(session).Where(p => p.Status is PlanStatus.Draft or PlanStatus.Active)
            .OrderBy(p => p.Status == PlanStatus.Active ? 0 : 1).ToList();
        _habit = habitId is int id ? services.Habits.List(session).FirstOrDefault(h => h.Id == id) : null;

        Content.Add(new SectionLabel("BIỂU TƯỢNG"));
        Content.Add(_icon);
        Content.Add(new SectionLabel("THÔNG TIN"));
        Content.Add(new HRow(3, 2).Add(_name, _category));
        Content.Add(_description);
        Content.Add(new HRow(1, 1).Add(_unit, _defaultTarget));

        var scheduleHeader = new Panel { Height = Theme.S(44), BackColor = Theme.Surface };
        var scheduleLabel = new Label
        {
            Text = "Đặt lịch & nhắc nhở trong một mục tiêu", Font = Theme.BodyStrong, ForeColor = Theme.Text, AutoSize = true,
            BackColor = Theme.Surface, UseMnemonic = false, Location = new Point(Theme.S(52), Theme.S(14)),
        };
        _scheduled.Location = new Point(0, Theme.S(13));
        scheduleHeader.Controls.AddRange([_scheduled, scheduleLabel]);
        Content.Add(new SectionLabel("LỊCH"));
        Content.Add(scheduleHeader);
        _scheduleBox.Controls.AddRange([_goal, _goalNote, _schedule]);
        Content.Add(_scheduleBox);

        _category.SetItems(_categories.Select(c => new Choice(c.Category.Id, c.Category.Name, Theme.ColorOf(c.Category.Color)))
            .Append(new Choice(NewCategory, "＋ Tạo danh mục mới…")), _habit?.CategoryId);
        _category.SelectionChanged += (_, _) => OnCategoryChanged();
        _goal.SetItems(_goals.Select(g => new Choice(g.Id, $"{g.Name} · {g.Status.ToVietnamese()}")));
        _goal.SelectionChanged += (_, _) => LoadSchedule();
        _scheduled.CheckedChanged += (_, _) => _scheduleBox.Visible = _scheduled.Checked;
        _unit.Input.TextChanged += (_, _) => _schedule.SetTargetHint(_unit.Text);

        if (_habit != null)
        {
            _icon.Value = _habit.Icon;
            _name.Text = _habit.Name;
            _description.Text = _habit.Description ?? "";
            _unit.Text = _habit.Unit;
            _defaultTarget.Value = _habit.DefaultTarget;
            _scheduledIn = _goals.FirstOrDefault(g => g.Habits.Any(h => h.HabitId == _habit.Id))?.Id;
            if (_scheduledIn != null)
                _goal.Select(_scheduledIn);
            var delete = AddFooterLeft(new AppButton("Xóa thói quen", ButtonKind.Ghost, Icons.Delete));
            delete.ForeColor = Theme.Danger;
            delete.Click += (_, _) => DeleteHabit();
        }
        else
        {
            _icon.Value = HabitIcons.All[0].Key;
            _defaultTarget.Value = 30;
            _unit.Text = "phút";
        }
        _scheduled.SetSilently(_goals.Count > 0 && (_habit is null || _scheduledIn != null));
        _scheduleBox.Visible = _scheduled.Checked;
        _scheduled.Enabled = _goals.Count > 0;
        if (_goals.Count == 0)
            scheduleLabel.Text = "Chưa có mục tiêu Nháp/Đang chạy — tạo ở trang Mục tiêu để đặt lịch";
        OnCategoryChanged();
        LoadSchedule();

        var save = AddFooter(new AppButton(_habit is null ? "Tạo thói quen" : "Lưu thay đổi", ButtonKind.Primary, Icons.Check));
        save.Click += async (_, _) => await SaveAsync(save);
        var cancel = AddFooter(new AppButton("Hủy"));
        cancel.Click += (_, _) => Close();
        CancelButton = cancel;
        Shown += (_, _) => _name.FocusInput();
    }

    private void OnCategoryChanged()
    {
        if (_category.SelectedId == NewCategory)
        {
            var name = PromptDialog.Ask(this, "Danh mục mới", "Tên danh mục");
            int? created = null;
            if (!string.IsNullOrWhiteSpace(name))
            {
                var color = Theme.CategoryColors[_categories.Count % Theme.CategoryColors.Length];
                if (_guard.Run(() => created = _services.Categories.Create(_shell.Session, name, color).Id, $"Đã tạo danh mục \"{name.Trim()}\""))
                {
                    _categories = _services.Categories.List(_shell.Session);
                    _category.SetItems(_categories.Select(c => new Choice(c.Category.Id, c.Category.Name, Theme.ColorOf(c.Category.Color)))
                        .Append(new Choice(NewCategory, "＋ Tạo danh mục mới…")), created, keep: false);
                }
            }
            if (created is null)
                _category.Select(_categories.FirstOrDefault()?.Category.Id);
        }
        var category = _categories.FirstOrDefault(c => c.Category.Id == _category.SelectedId);
        _icon.Tint = category is null ? Theme.Primary : Theme.ColorOf(category.Category.Color);
        _icon.Invalidate();
    }

    private void LoadSchedule()
    {
        var goal = _goals.FirstOrDefault(g => g.Id == _goal.SelectedId);
        if (goal is null) return;
        var existing = goal.Habits.FirstOrDefault(h => h.HabitId == _habit?.Id);
        _schedule.Load(existing is null ? null : new PlanHabitInput(existing.HabitId, existing.TargetValue, existing.Rule.ToSpec(), existing.StartTime,
            existing.DurationMinutes, existing.ReminderMinutesBefore, existing.ScheduleStartDate), _defaultTarget.Value ?? 1,
            _shell.Prefs.DefaultReminderMinutes, goal.StartDate, goal.EndDate);
        _goalNote.Text = $"{goal.StartDate:dd/MM/yyyy} – {goal.EndDate:dd/MM/yyyy} · " +
            (goal.Status == PlanStatus.Active ? "Thay đổi áp dụng cho các lượt chưa ghi từ bây giờ."
                : "Lịch được sinh khi bạn kích hoạt mục tiêu.");
    }

    private async Task SaveAsync(AppButton save)
    {
        _guard.Clear();
        if (_category.SelectedId is not int categoryId || categoryId == NewCategory)
        {
            _category.Error = "Hãy chọn danh mục (BR09: tạo danh mục trước khi tạo thói quen).";
            return;
        }
        if (!_defaultTarget.TryRead(out var target, "Mục tiêu mặc định"))
            return;
        PlanHabitInput? schedule = null;
        var goalId = _scheduled.Checked ? _goal.SelectedId : null;
        if (goalId != null && (schedule = _schedule.Read(_habit?.Id ?? 0, _guard)) is null)
            return;

        // Đọc giá trị trên luồng giao diện trước khi chạy nền (control WinForms không được đụng từ luồng khác).
        var (session, name, unit, icon, description) = (_shell.Session, _name.Text, _unit.Text, _icon.Value, _description.Text);
        var habitId = _habit?.Id ?? _savedId;
        if (!await _guard.RunAsync(save, () =>
            {
                if (habitId is int id)
                    _services.Habits.Update(session, id, categoryId, name, unit, target, icon, description);
                else
                    habitId = _services.Habits.Create(session, categoryId, name, unit, target, icon, description).Id;
            }))
            return;
        _savedId = habitId;

        // Thói quen đã lưu; lịch là bước thứ hai (lỗi trùng giờ… thì giữ hộp thoại mở để sửa lịch).
        if (goalId is int planId && schedule != null)
        {
            if (!await _guard.RunAsync(save, () => _services.Plans.ScheduleHabit(session, planId, schedule with { HabitId = habitId!.Value })))
            {
                if (_habit is null)
                    save.Text = "Lưu lịch";
                return;
            }
        }
        else if (!_scheduled.Checked && _scheduledIn is int oldPlan && habitId is int hid)
        {
            if (ConfirmDialog.Ask(this, "Bỏ lịch?", "Bỏ lịch của thói quen này khỏi mục tiêu? Các lượt chưa ghi trong tương lai sẽ bị xóa, lịch sử giữ nguyên.", "Bỏ lịch", danger: true)
                && !_guard.Run(() => _services.Plans.UnscheduleHabit(session, oldPlan, hid)))
                return;
        }
        Toast.Show(_shell, _habit is null ? $"Đã tạo thói quen \"{name.Trim()}\"" : "Đã lưu thay đổi");
        DialogResult = DialogResult.OK;
        Close();
    }

    private void DeleteHabit()
    {
        if (_habit is null || !ConfirmDialog.Ask(this, "Xóa thói quen?", $"Xóa \"{_habit.Name}\" vĩnh viễn? Chỉ xóa được thói quen chưa từng có lịch; nếu đã có lịch sử, hãy lưu trữ.", "Xóa", danger: true))
            return;
        if (_guard.Run(() => _services.Habits.Delete(_shell.Session, _habit.Id)))
        {
            Toast.Show(_shell, $"Đã xóa \"{_habit.Name}\"");
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
