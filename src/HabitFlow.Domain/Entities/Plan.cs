namespace HabitFlow.Domain;

/// <summary>
/// Kế hoạch rèn luyện (aggregate root của PlanHabit). BR08: máy trạng thái
/// Nháp → Đang chạy → Hoàn tất/Hủy, Nháp → Hủy; chuyển khác bị guard chặn.
/// </summary>
public sealed class Plan
{
    public const int MaxYears = 5;

    private static readonly HashSet<(PlanStatus From, PlanStatus To)> AllowedTransitions =
    [
        (PlanStatus.Draft, PlanStatus.Active),
        (PlanStatus.Draft, PlanStatus.Cancelled),
        (PlanStatus.Active, PlanStatus.Completed),
        (PlanStatus.Active, PlanStatus.Cancelled)
    ];

    private readonly List<PlanHabit> _habits = [];

    public int Id { get; internal set; }
    public int UserId { get; }
    public string Name { get; private set; }
    public string? Note { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public PlanStatus Status { get; private set; }
    public PlanPriority Priority { get; private set; } = PlanPriority.Medium;
    public IReadOnlyList<PlanHabit> Habits => _habits.AsReadOnly();

    public Plan(int userId, string name, DateOnly startDate, DateOnly endDate, string? note = null, PlanPriority priority = PlanPriority.Medium)
    {
        UserId = userId;
        Status = PlanStatus.Draft;
        Priority = ValidPriority(priority);
        (Name, Note) = ValidText(name, note);
        (StartDate, EndDate) = ValidPeriod(startDate, endDate);
    }

    public void Rename(string name, string? note)
    {
        EnsureEditable();
        (Name, Note) = ValidText(name, note);
    }

    public void SetPriority(PlanPriority priority)
    {
        EnsureEditable();
        Priority = ValidPriority(priority);
    }

    /// <summary>Thời hạn chỉ đổi được khi còn Nháp vì lịch đã sinh phụ thuộc vào nó.</summary>
    public void ChangePeriod(DateOnly startDate, DateOnly endDate)
    {
        if (Status != PlanStatus.Draft)
            throw new BusinessRuleException("BR08", "Chỉ đổi được thời hạn khi kế hoạch còn ở trạng thái Nháp.");
        (StartDate, EndDate) = ValidPeriod(startDate, endDate);
    }

    public void AddHabit(PlanHabit planHabit)
    {
        EnsureEditable();
        if (_habits.Any(h => h.HabitId == planHabit.HabitId))
            throw new BusinessRuleException("BR02", "Thói quen này đã có trong kế hoạch.");
        planHabit.PlanId = Id;
        _habits.Add(planHabit);
    }

    public PlanHabit FindHabit(int habitId) =>
        _habits.FirstOrDefault(h => h.HabitId == habitId)
        ?? throw new BusinessRuleException("BR08", "Thói quen không có trong kế hoạch.");

    public PlanHabit RemoveHabit(int habitId)
    {
        EnsureEditable();
        var planHabit = FindHabit(habitId);
        _habits.Remove(planHabit);
        return planHabit;
    }

    public void Activate()
    {
        if (_habits.Count == 0)
            throw new BusinessRuleException("BR08", "Kế hoạch phải có ít nhất một thói quen trước khi kích hoạt.");
        MoveTo(PlanStatus.Active);
    }

    public void Complete() => MoveTo(PlanStatus.Completed);

    public void Cancel() => MoveTo(PlanStatus.Cancelled);

    public void EnsureEditable()
    {
        if (Status is not (PlanStatus.Draft or PlanStatus.Active))
            throw new BusinessRuleException("BR08", $"Kế hoạch đã {Status.ToVietnamese().ToLowerInvariant()}, không thể chỉnh sửa.");
    }

    /// <summary>Kế hoạch đã hủy (hoặc chưa kích hoạt) không nhận kết quả mới; kế hoạch hoàn tất vẫn cho ghi bù.</summary>
    public void EnsureAcceptsResults()
    {
        if (Status is not (PlanStatus.Active or PlanStatus.Completed))
            throw new BusinessRuleException("BR08", $"Kế hoạch đang ở trạng thái \"{Status.ToVietnamese()}\", không thể ghi kết quả.");
    }

    /// <summary>Lịch của toàn kế hoạch, mỗi lượt kèm PlanHabit sinh ra nó (để dựng khung giờ khi kiểm tra trùng lịch).</summary>
    public IReadOnlyList<ScheduledOccurrence> GenerateSchedule(DateTime? notBefore = null) =>
        _habits.SelectMany(h => h.GenerateOccurrences(StartDate, EndDate, notBefore)
                .Select(o => new ScheduledOccurrence(h, o)))
            .ToList();

    internal static Plan Restore(int id, int userId, string name, string? note, DateOnly startDate, DateOnly endDate,
        PlanStatus status, IEnumerable<PlanHabit> habits, PlanPriority priority = PlanPriority.Medium)
    {
        var plan = new Plan(userId, name, startDate, endDate, note, priority) { Id = id, Status = status };
        plan._habits.AddRange(habits);
        return plan;
    }

    private void MoveTo(PlanStatus target)
    {
        if (!AllowedTransitions.Contains((Status, target)))
            throw new InvalidStateTransitionException(Status, target);
        Status = target;
    }

    private static PlanPriority ValidPriority(PlanPriority priority) => Enum.IsDefined(priority)
        ? priority
        : throw new ValidationException(nameof(Priority), "Mức ưu tiên không hợp lệ.");

    private static (string, string?) ValidText(string name, string? note) =>
        (Text.Required(name, nameof(Name), "Tên kế hoạch", 100), Text.Optional(note, nameof(Note), "Ghi chú", 500));

    private static (DateOnly, DateOnly) ValidPeriod(DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate)
            throw new ValidationException(nameof(EndDate), "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        if (endDate > startDate.AddYears(MaxYears))
            throw new ValidationException(nameof(EndDate), $"Kế hoạch dài tối đa {MaxYears} năm.");
        return (startDate, endDate);
    }
}
