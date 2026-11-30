using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Views;

/// <summary>
/// Thiết lập lịch của một thói quen trong mục tiêu: tần suất Hằng ngày / Hằng tuần / Tùy chỉnh (mỗi n giờ–năm
/// hoặc ngày cố định trong tháng), giờ, thời lượng, mục tiêu mỗi lượt và nhắc trước. Dùng chung cho
/// hộp thoại thói quen và hộp thoại mục tiêu.
/// </summary>
public sealed class ScheduleEditor : Stack
{
    private static readonly IntervalUnit[] Units = Enum.GetValues<IntervalUnit>();

    private readonly Segmented _frequency = new("Hằng ngày", "Hằng tuần", "Tùy chỉnh");
    private readonly WeekdayPicker _weekdays = new();
    private readonly Segmented _customKind = new("Theo chu kỳ", "Ngày trong tháng");
    private readonly NumberField _every = new("Lặp lại mỗi", placeholder: "1,5");
    private readonly SelectField _unit = new("Đơn vị");
    private readonly NumberField _monthDay = new("Ngày trong tháng", "Tháng ngắn hơn: dời về ngày cuối tháng");
    private readonly TimeField _time = new("Giờ bắt đầu");
    private readonly DateField _startDate = new("Ngày bắt đầu");
    private DateOnly _planStart, _planEnd;
    private readonly NumberField _duration = new("Thời lượng (phút)");
    private readonly NumberField _target = new("Mục tiêu mỗi lượt");
    private readonly Switch _remind = new();
    private readonly NumberField _remindMinutes = new(null, placeholder: "10");
    private readonly Label _weekdayHint;
    private readonly HRow _intervalRow, _monthRow, _remindRow;
    private readonly Control _customRow;

    public ScheduleEditor()
    {
        BackColor = Theme.Surface;
        Gap = Theme.S(8);
        _unit.SetItems(Units.Select((u, i) => new Choice(i, u.ToVietnamese())), select: (int)IntervalUnit.Day);
        _weekdayHint = new Label { Text = "Chọn các thứ trong tuần sẽ thực hiện", Font = Theme.Caption, ForeColor = Theme.Muted, BackColor = Theme.Surface, Height = Theme.S(18), UseMnemonic = false };

        var freqRow = new Panel { Height = _frequency.Height, BackColor = Theme.Surface };
        freqRow.Controls.Add(_frequency);
        _customRow = new Panel { Height = _customKind.Height, BackColor = Theme.Surface };
        _customRow.Controls.Add(_customKind);
        _intervalRow = new HRow(1, 1).Add(_every, _unit);
        _monthRow = new HRow(1, 1).Add(_monthDay, new Panel { BackColor = Theme.Surface, Height = 1 });
        var timeRow = new HRow(1, 1).Add(_startDate, _time);
        var targetRow = new HRow(1, 1).Add(_duration, _target);

        var remindLabel = new Label { Text = "Nhắc trước giờ thực hiện", Font = Theme.Body, ForeColor = Theme.Text, AutoSize = true, BackColor = Theme.Surface, UseMnemonic = false };
        var minutes = new Label { Text = "phút", Font = Theme.Body, ForeColor = Theme.Text2, AutoSize = true, BackColor = Theme.Surface, UseMnemonic = false };
        var remindLine = new Panel { Height = Theme.S(40), BackColor = Theme.Surface };
        remindLine.Controls.AddRange([_remind, remindLabel, _remindMinutes, minutes]);
        remindLine.Resize += (_, _) =>
        {
            _remind.Location = new Point(0, Theme.S(9));
            remindLabel.Location = new Point(_remind.Right + Theme.S(10), Theme.S(10));
            _remindMinutes.SetBounds(remindLabel.Right + Theme.S(16), 0, Theme.S(80), Theme.S(40));
            minutes.Location = new Point(_remindMinutes.Right + Theme.S(8), Theme.S(10));
        };
        _remindMinutes.Height = Theme.S(38);
        _remindRow = new HRow().Add(remindLine);

        Controls.AddRange([freqRow, _weekdays, _weekdayHint, _customRow, _intervalRow, _monthRow, timeRow, targetRow, _remindRow]);
        _frequency.SelectedIndexChanged += (_, _) => UpdateVisibility();
        _customKind.SelectedIndexChanged += (_, _) => UpdateVisibility();
        _remind.CheckedChanged += (_, _) => _remindMinutes.Enabled = _remind.Checked;
    }

    public Guard Bind(Guard guard) => guard
        .Field(nameof(PlanHabit.ScheduleStartDate), _startDate)
        .Field("TargetValue", _target).Field("DurationMinutes", _duration).Field("ReminderMinutesBefore", _remindMinutes)
        .Field("Value", _every).Field("IntervalValue", _every).Field("IntervalUnit", _unit).Field("MonthDay", _monthDay).Field("Day", _monthDay);

    private void UpdateVisibility()
    {
        var weekly = _frequency.SelectedIndex == 1;
        var custom = _frequency.SelectedIndex == 2;
        _weekdays.Visible = _weekdayHint.Visible = weekly;
        _customRow.Visible = custom;
        _intervalRow.Visible = custom && _customKind.SelectedIndex == 0;
        _monthRow.Visible = custom && _customKind.SelectedIndex == 1;
    }

    /// <summary>Nạp lịch có sẵn (null = mặc định hằng ngày 07:00, 30 phút, nhắc 10 phút).</summary>
    public void Load(PlanHabitInput? input, decimal defaultTarget, int defaultReminder, DateOnly planStart, DateOnly planEnd)
    {
        (_planStart, _planEnd) = (planStart, planEnd);
        _startDate.Value = input?.ScheduleStartDate ?? planStart;
        var spec = input?.Recurrence ?? new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day);
        var daily = spec is { Kind: IntervalRecurrence.KindKey, IntervalValue: 1, IntervalUnit: IntervalUnit.Day } or { Kind: WeekdayRecurrence.KindKey, Weekdays.Count: 7 };
        _frequency.SelectedIndex = daily ? 0 : spec.Kind == WeekdayRecurrence.KindKey ? 1 : 2;
        _customKind.SelectedIndex = spec.Kind == MonthlyDayRecurrence.KindKey ? 1 : 0;
        _weekdays.SetDays(spec.Kind == WeekdayRecurrence.KindKey ? spec.Weekdays ?? [] : [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);
        _every.Value = spec.Kind == IntervalRecurrence.KindKey ? spec.IntervalValue ?? 1 : 2;
        _unit.Select((int)(spec.IntervalUnit ?? IntervalUnit.Day));
        _monthDay.Value = spec.MonthDay ?? 1;
        _time.Value = input?.StartTime ?? new TimeOnly(7, 0);
        _duration.Value = input?.DurationMinutes ?? 30;
        _target.Value = input?.TargetValue ?? defaultTarget;
        _remind.SetSilently(input is null || input.ReminderMinutesBefore.HasValue);
        _remindMinutes.Value = input?.ReminderMinutesBefore ?? defaultReminder;
        _remindMinutes.Enabled = _remind.Checked;
        UpdateVisibility();
    }

    public void SetTargetHint(string unit) => _target.Input.AccessibleDescription = unit;

    /// <summary>Đọc lịch; lỗi định dạng hiện ngay tại ô và trả về null. Quy tắc nghiệp vụ do Domain kiểm khi lưu.</summary>
    public PlanHabitInput? Read(int habitId, Guard guard)
    {
        guard.Clear();
        if (!guard.Run(() => PlanHabit.ValidateStartDate(_startDate.Value, _planStart, _planEnd)))
            return null;
        if (!_target.TryRead(out var target, "Mục tiêu") || !_duration.TryRead(out var duration, "Thời lượng") || !_time.TryRead(out var time))
            return null;
        int? remind = null;
        if (_remind.Checked)
        {
            if (!_remindMinutes.TryRead(out var r, "Số phút nhắc"))
                return null;
            remind = (int)r;
        }
        RecurrenceSpec spec;
        switch (_frequency.SelectedIndex)
        {
            case 0:
                spec = new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day);
                break;
            case 1:
                if (_weekdays.Days.Count == 0)
                {
                    guard.Fail("Hãy chọn ít nhất một thứ trong tuần.");
                    return null;
                }
                spec = new RecurrenceSpec(WeekdayRecurrence.KindKey, Weekdays: _weekdays.Days.ToList());
                break;
            default:
                if (_customKind.SelectedIndex == 1)
                {
                    if (!_monthDay.TryRead(out var day, "Ngày trong tháng"))
                        return null;
                    spec = new RecurrenceSpec(MonthlyDayRecurrence.KindKey, MonthDay: (int)day);
                }
                else
                {
                    if (!_every.TryRead(out var every, "Chu kỳ"))
                        return null;
                    spec = new RecurrenceSpec(IntervalRecurrence.KindKey, every, Units[_unit.SelectedId ?? (int)IntervalUnit.Day]);
                }
                break;
        }
        return new PlanHabitInput(habitId, target, spec, time, (int)duration, remind,
            _startDate.Value == _planStart ? null : _startDate.Value);
    }
}
