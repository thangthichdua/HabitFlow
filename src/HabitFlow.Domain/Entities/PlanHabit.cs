namespace HabitFlow.Domain;

public sealed record ScheduledOccurrence(PlanHabit Source, HabitOccurrence Occurrence)
{
    public TimeSlot Slot(string label) => Source.SlotAt(Occurrence.DueAt, label);
}

/// <summary>
/// Lớp liên kết n–n Plan ↔ Habit có thuộc tính: mục tiêu, luật lặp (Strategy), giờ bắt đầu, thời lượng, nhắc trước.
/// Là Context của Strategy: chỉ gọi RecurrenceRule qua lớp cha.
/// </summary>
public sealed class PlanHabit
{
    public const int MaxOccurrences = 3000;

    public int Id { get; internal set; }
    public int PlanId { get; internal set; }
    public int HabitId { get; }
    public decimal TargetValue { get; private set; }
    public RecurrenceRule Rule { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public DateOnly? ScheduleStartDate { get; private set; }
    public int DurationMinutes { get; private set; }
    public int? ReminderMinutesBefore { get; private set; }

    public PlanHabit(int habitId, decimal targetValue, RecurrenceRule rule, TimeOnly startTime, int durationMinutes,
        int? reminderMinutesBefore, DateOnly? scheduleStartDate = null)
    {
        HabitId = habitId;
        Rule = rule;
        Reconfigure(targetValue, rule, startTime, durationMinutes, reminderMinutesBefore, scheduleStartDate);
    }

    public void Reconfigure(decimal targetValue, RecurrenceRule rule, TimeOnly startTime, int durationMinutes,
        int? reminderMinutesBefore, DateOnly? scheduleStartDate = null)
    {
        if (targetValue <= 0)
            throw new ValidationException(nameof(TargetValue), "Mục tiêu phải lớn hơn 0.");
        Quantity.EnsureWithinMax(targetValue, nameof(TargetValue), "Mục tiêu mỗi lượt");
        if (durationMinutes is < 1 or > 1440)
            throw new ValidationException(nameof(DurationMinutes), "Thời lượng phải từ 1 đến 1440 phút.");
        if (durationMinutes > rule.MinimumGapMinutes)
            throw new ValidationException(nameof(DurationMinutes),
                "Thời lượng dài hơn khoảng cách giữa hai lượt lặp, các lượt sẽ chồng lên nhau.");
        if (reminderMinutesBefore is int reminder && (reminder < 0 || reminder > 1440 || reminder >= rule.MinimumGapMinutes))
            throw new ValidationException(nameof(ReminderMinutesBefore),
                "Nhắc trước phải từ 0 đến 1440 phút và ngắn hơn khoảng cách giữa hai lượt.");

        TargetValue = targetValue;
        Rule = rule;
        StartTime = startTime;
        ScheduleStartDate = scheduleStartDate;
        DurationMinutes = durationMinutes;
        ReminderMinutesBefore = reminderMinutesBefore;
    }

    public TimeSlot SlotAt(DateTime dueAt, string label) => new(dueAt, dueAt.AddMinutes(DurationMinutes), label);

    /// <summary>
    /// BR01: mốc lặp là ngày bắt đầu lịch của thói quen (mặc định theo kế hoạch); notBefore bỏ các lượt
    /// trước mốc (kích hoạt kế hoạch bắt đầu trong quá khứ, hoặc cập nhật kế hoạch đang chạy).
    /// </summary>
    public IReadOnlyList<HabitOccurrence> GenerateOccurrences(DateOnly planStart, DateOnly planEnd, DateTime? notBefore = null)
    {
        ValidateStartDate(ScheduleStartDate, planStart, planEnd);
        var occurrences = Rule.Occurrences(ScheduleStartDate ?? planStart, planEnd, StartTime)
            .Where(at => notBefore is null || at >= notBefore)
            .Take(MaxOccurrences + 1)
            .Select(at => new HabitOccurrence(Id, at, TargetValue))
            .ToList();
        if (occurrences.Count > MaxOccurrences)
            throw new BusinessRuleException("BR01",
                $"Lịch lặp sinh quá {MaxOccurrences:N0} lượt trong thời hạn kế hoạch; hãy tăng chu kỳ hoặc rút ngắn kế hoạch.");
        return occurrences;
    }

    public static void ValidateStartDate(DateOnly? startDate, DateOnly planStart, DateOnly planEnd)
    {
        if (startDate < planStart || startDate > planEnd)
            throw new ValidationException(nameof(ScheduleStartDate),
                $"Ngày bắt đầu thói quen phải nằm trong thời hạn mục tiêu ({planStart:dd/MM/yyyy} – {planEnd:dd/MM/yyyy}).");
    }

    internal static PlanHabit Restore(int id, int planId, int habitId, decimal targetValue, RecurrenceRule rule,
        TimeOnly startTime, int durationMinutes, int? reminderMinutesBefore, DateOnly? scheduleStartDate = null) =>
        new(habitId, targetValue, rule, startTime, durationMinutes, reminderMinutesBefore, scheduleStartDate) { Id = id, PlanId = planId };
}
