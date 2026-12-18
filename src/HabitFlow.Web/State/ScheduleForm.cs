using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Design;

namespace HabitFlow.Web;

/// <summary>
/// Dữ liệu ô nhập lịch của một thói quen trong mục tiêu (Hằng ngày / Hằng tuần / Tùy chỉnh). Cùng quy tắc với
/// Views/ScheduleEditor.cs bên WinForms; quy tắc nghiệp vụ vẫn do Domain kiểm khi lưu.
/// </summary>
public sealed class ScheduleForm
{
    public static readonly DayOfWeek[] Order =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static readonly string[] Fields =
        [nameof(PlanHabit.ScheduleStartDate), "TargetValue", "DurationMinutes", "ReminderMinutesBefore", "Value", "IntervalValue",
         "IntervalUnit", "MonthDay", "Day", "StartTime", "Weekdays"];

    public int Frequency { get; set; }
    public HashSet<DayOfWeek> Days { get; } = [];
    public int CustomKind { get; set; }
    public string Every { get; set; } = "2";
    public IntervalUnit Unit { get; set; } = IntervalUnit.Day;
    public string MonthDay { get; set; } = "1";
    public DateOnly StartDate { get; set; }
    public TimeOnly Time { get; set; } = new(7, 0);
    public string Duration { get; set; } = "30";
    public string Target { get; set; } = "1";
    public bool Remind { get; set; } = true;
    public string RemindMinutes { get; set; } = "10";
    public DateOnly PlanStart { get; private set; }
    public DateOnly PlanEnd { get; private set; }

    /// <summary>Nạp lịch có sẵn (null = mặc định hằng ngày 07:00, 30 phút, nhắc theo tùy chọn).</summary>
    public static ScheduleForm Load(PlanHabitInput? input, decimal defaultTarget, int defaultReminder, DateOnly planStart, DateOnly planEnd)
    {
        var spec = input?.Recurrence ?? new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day);
        var daily = spec is { Kind: IntervalRecurrence.KindKey, IntervalValue: 1, IntervalUnit: IntervalUnit.Day }
            or { Kind: WeekdayRecurrence.KindKey, Weekdays.Count: 7 };
        var form = new ScheduleForm
        {
            PlanStart = planStart,
            PlanEnd = planEnd,
            StartDate = input?.ScheduleStartDate ?? planStart,
            Frequency = daily ? 0 : spec.Kind == WeekdayRecurrence.KindKey ? 1 : 2,
            CustomKind = spec.Kind == MonthlyDayRecurrence.KindKey ? 1 : 0,
            Every = Format.Number(spec.Kind == IntervalRecurrence.KindKey ? spec.IntervalValue ?? 1 : 2),
            Unit = spec.IntervalUnit ?? IntervalUnit.Day,
            MonthDay = (spec.MonthDay ?? 1).ToString(),
            Time = input?.StartTime ?? new TimeOnly(7, 0),
            Duration = (input?.DurationMinutes ?? 30).ToString(),
            Target = Format.Number(input?.TargetValue ?? defaultTarget),
            Remind = input is null || input.ReminderMinutesBefore.HasValue,
            RemindMinutes = (input?.ReminderMinutesBefore ?? defaultReminder).ToString(),
        };
        foreach (var day in spec.Kind == WeekdayRecurrence.KindKey ? spec.Weekdays ?? [] : [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday])
            form.Days.Add(day);
        return form;
    }

    /// <summary>Đọc lịch; lỗi định dạng hiện tại ô và trả về null.</summary>
    public PlanHabitInput? Read(int habitId, AppState app, FormErrors errors)
    {
        errors.Clear();
        if (!app.Run(() => PlanHabit.ValidateStartDate(StartDate, PlanStart, PlanEnd), errors: errors))
            return null;
        if (!AppState.ReadNumber(Target, "TargetValue", "Mục tiêu", errors, out var target)
            | !AppState.ReadNumber(Duration, "DurationMinutes", "Thời lượng", errors, out var duration))
            return null;
        int? remind = null;
        if (Remind)
        {
            if (!AppState.ReadNumber(RemindMinutes, "ReminderMinutesBefore", "Số phút nhắc", errors, out var r))
                return null;
            remind = (int)r;
        }
        RecurrenceSpec spec;
        switch (Frequency)
        {
            case 0:
                spec = new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day);
                break;
            case 1:
                if (Days.Count == 0)
                {
                    errors.Set("Weekdays", "Hãy chọn ít nhất một thứ trong tuần.");
                    return null;
                }
                spec = new RecurrenceSpec(WeekdayRecurrence.KindKey, Weekdays: Order.Where(Days.Contains).ToList());
                break;
            default:
                if (CustomKind == 1)
                {
                    if (!AppState.ReadNumber(MonthDay, "MonthDay", "Ngày trong tháng", errors, out var day))
                        return null;
                    spec = new RecurrenceSpec(MonthlyDayRecurrence.KindKey, MonthDay: (int)day);
                }
                else
                {
                    if (!AppState.ReadNumber(Every, "IntervalValue", "Chu kỳ", errors, out var every))
                        return null;
                    spec = new RecurrenceSpec(IntervalRecurrence.KindKey, every, Unit);
                }
                break;
        }
        return new PlanHabitInput(habitId, target, spec, Time, (int)duration, remind, StartDate == PlanStart ? null : StartDate);
    }

    /// <summary>"Từ 05/12 · Hằng ngày · 07:00–07:30 · 30 phút · nhắc trước 10′".</summary>
    public static string Summary(PlanHabitInput input, string? unit, RecurrenceRuleFactory rules)
    {
        string frequency;
        try { frequency = ReportService.Frequency(rules.Create(input.Recurrence)); }
        catch (HabitFlowException) { frequency = input.Recurrence.Kind; }
        var end = input.StartTime.AddMinutes(input.DurationMinutes);
        return (input.ScheduleStartDate is { } start ? $"Từ {start:dd/MM/yyyy} · " : "") +
               $"{frequency} · {input.StartTime:HH:mm}–{end:HH:mm} · {Format.Number(input.TargetValue)} {unit}" +
               (input.ReminderMinutesBefore is { } r ? $" · nhắc trước {r}′" : "");
    }
}
