namespace HabitFlow.Domain;

/// <summary>
/// Một lượt thực hiện theo lịch. TargetSnapshot giữ mục tiêu tại lúc sinh lượt (BR07), nên sửa mục tiêu
/// về sau không làm sai báo cáo cũ.
/// </summary>
public sealed class HabitOccurrence
{
    /// <summary>Số ngày được ghi bù sau ngày của lượt (BR04).</summary>
    public const int CatchUpDays = 2;

    public int Id { get; internal set; }
    public int PlanHabitId { get; internal set; }
    public DateTime DueAt { get; }
    public decimal TargetSnapshot { get; }
    public OccurrenceStatus Status { get; private set; }
    public decimal? ActualValue { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public int BonusPoints { get; private set; }
    public DateTime? ReminderSentAt { get; private set; }

    internal HabitOccurrence(int planHabitId, DateTime dueAt, decimal targetSnapshot)
    {
        PlanHabitId = planHabitId;
        DueAt = dueAt;
        TargetSnapshot = targetSnapshot;
        Status = OccurrenceStatus.Pending;
    }

    public DateOnly DueDate => DateOnly.FromDateTime(DueAt);

    public OccurrenceOutcome OutcomeAt(DateTime now) => Status switch
    {
        OccurrenceStatus.Done => OccurrenceOutcome.Done,
        OccurrenceStatus.Missed => OccurrenceOutcome.Missed,
        _ when IsCatchUpExpired(now) => OccurrenceOutcome.Missed,
        _ when DueAt > now => OccurrenceOutcome.Future,
        _ => OccurrenceOutcome.Open
    };

    /// <summary>
    /// BR03 + BR04: đạt khi thực tế ≥ mục tiêu; không ghi trước ngày của lượt; ghi bù tối đa CatchUpDays ngày;
    /// +1 điểm khi đạt trước giờ hẹn trong cùng ngày. Sửa lại mà vẫn đạt thì giữ thời điểm và điểm thưởng ban đầu.
    /// </summary>
    public void RecordResult(decimal actual, DateTime now)
    {
        if (actual < 0)
            throw new ValidationException(nameof(ActualValue), "Kết quả thực tế không được âm.");
        Quantity.EnsureWithinMax(actual, nameof(ActualValue), "Kết quả thực tế");
        if (DueDate > DateOnly.FromDateTime(now))
            throw new BusinessRuleException("BR04", "Chưa đến ngày của lượt này, không thể ghi nhận trước.");
        if (Status == OccurrenceStatus.Missed || IsCatchUpExpired(now))
            throw new BusinessRuleException("BR04", $"Đã quá {CatchUpDays} ngày ghi bù, lượt này được tính là bỏ lỡ.");

        ActualValue = actual;
        if (actual < TargetSnapshot)
        {
            Status = OccurrenceStatus.Pending;
            CompletedAt = null;
            BonusPoints = 0;
            return;
        }
        if (Status == OccurrenceStatus.Done)
            return;
        Status = OccurrenceStatus.Done;
        CompletedAt = now;
        BonusPoints = DueDate == DateOnly.FromDateTime(now) && now < DueAt ? 1 : 0;
    }

    /// <summary>Lượt chưa đạt mà đã hết hạn ghi bù thì chốt là Bỏ lỡ; trả về true nếu trạng thái đổi.</summary>
    public bool CloseIfOverdue(DateTime now)
    {
        if (Status != OccurrenceStatus.Pending || !IsCatchUpExpired(now))
            return false;
        Status = OccurrenceStatus.Missed;
        return true;
    }

    /// <summary>BR11: nhắc một lần trong khoảng [DueAt - minutesBefore, DueAt) khi lượt còn chờ.</summary>
    public bool ShouldRemind(DateTime now, int? minutesBefore) =>
        minutesBefore is int minutes
        && Status == OccurrenceStatus.Pending
        && ReminderSentAt is null
        && now >= DueAt.AddMinutes(-minutes)
        && now < DueAt;

    public void MarkReminded(DateTime now) => ReminderSentAt = now;

    internal static HabitOccurrence Restore(int id, int planHabitId, DateTime dueAt, decimal targetSnapshot,
        OccurrenceStatus status, decimal? actualValue, DateTime? completedAt, int bonusPoints, DateTime? reminderSentAt) =>
        new(planHabitId, dueAt, targetSnapshot)
        {
            Id = id,
            Status = status,
            ActualValue = actualValue,
            CompletedAt = completedAt,
            BonusPoints = bonusPoints,
            ReminderSentAt = reminderSentAt
        };

    private bool IsCatchUpExpired(DateTime now) => DateOnly.FromDateTime(now) > DueDate.AddDays(CatchUpDays);
}
