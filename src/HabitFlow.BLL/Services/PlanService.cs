using HabitFlow.Domain;

namespace HabitFlow.BLL;

public sealed record PlanHabitInput(
    int HabitId,
    decimal TargetValue,
    RecurrenceSpec Recurrence,
    TimeOnly StartTime,
    int DurationMinutes,
    int? ReminderMinutesBefore,
    DateOnly? ScheduleStartDate = null);

public sealed record PlanInput(
    int? PlanId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Note,
    IReadOnlyList<PlanHabitInput> Habits,
    PlanPriority Priority = PlanPriority.Medium);

/// <summary>Kết quả xem trước để Form cảnh báo trùng lịch ngay khi đang nhập (BR02 lớp UI).</summary>
public sealed record SchedulePreview(int OccurrenceCount, IReadOnlyList<DateTime> FirstOccurrences, string? ConflictMessage);

/// <summary>F3: lập, kích hoạt (UC03), cập nhật kế hoạch đang chạy (UC04), hoàn tất, hủy.</summary>
public sealed class PlanService(IUnitOfWorkFactory unitOfWork, IClock clock, RecurrenceRuleFactory rules)
{
    private static readonly PlanStatus[] ActiveOnly = [PlanStatus.Active];

    public IReadOnlyList<Plan> List(UserSession session)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        return work.Plans.ListByUser(session.UserId);
    }

    public Plan Get(UserSession session, int planId)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        return Load(work, session, planId);
    }

    public int SaveDraft(UserSession session, PlanInput input)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        LoadHabits(work, session, input);
        Plan plan;
        if (input.PlanId is int planId)
        {
            plan = Load(work, session, planId);
            if (plan.Status != PlanStatus.Draft)
                throw new BusinessRuleException("BR08", "Kế hoạch đang chạy phải dùng chức năng Cập nhật.");
            plan.Rename(input.Name, input.Note);
            plan.SetPriority(input.Priority);
            plan.ChangePeriod(input.StartDate, input.EndDate);
            Sync(plan, input, canRemove: _ => true);
            work.Plans.Update(plan);
        }
        else
        {
            plan = new Plan(session.UserId, input.Name, input.StartDate, input.EndDate, input.Note, input.Priority);
            Sync(plan, input, canRemove: _ => true);
            work.Plans.Add(plan);
        }
        work.Commit();
        return plan.Id;
    }

    /// <summary>Dựng kế hoạch tạm (không lưu), sinh lịch và dò trùng với các kế hoạch đang chạy khác.</summary>
    public SchedulePreview Preview(UserSession session, PlanInput input)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var habits = LoadHabits(work, session, input);
        var draft = new Plan(session.UserId, input.Name, input.StartDate, input.EndDate, input.Note);
        Sync(draft, input, canRemove: _ => true);
        var schedule = draft.GenerateSchedule(clock.Now.Date);
        var conflict = ScheduleConflictDetector.FindFirst(
            ExistingSlots(work, session, schedule, input.PlanId),
            schedule.Select(s => s.Slot(habits[s.Source.HabitId].Name)));
        return new SchedulePreview(
            schedule.Count,
            schedule.Select(s => s.Occurrence.DueAt).Order().Take(10).ToList(),
            conflict?.Describe());
    }

    /// <summary>UC03 – giao dịch phức hợp: đổi trạng thái kế hoạch + sinh toàn bộ lượt, kiểm trùng lịch, một transaction.</summary>
    public void Activate(UserSession session, int planId)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var plan = Load(work, session, planId);
        plan.Activate();
        var schedule = plan.GenerateSchedule(clock.Now.Date);
        EnsureNoConflict(work, session, plan, schedule, kept: []);
        work.Plans.Update(plan);
        work.Occurrences.AddRange(schedule.Select(s => s.Occurrence));
        work.Commit();
    }

    /// <summary>
    /// UC04 – giao dịch phức hợp: sửa cấu hình, xóa lượt tương lai chưa ghi nhận, sinh lại từ bây giờ.
    /// Lượt quá khứ và lượt đã ghi nhận giữ nguyên (BR07).
    /// </summary>
    public void UpdateActive(UserSession session, PlanInput input)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        using var work = unitOfWork.Begin();
        var plan = Load(work, session, input.PlanId ?? throw new ValidationException("PlanId", "Chưa chọn kế hoạch."));
        if (plan.Status != PlanStatus.Active)
            throw new BusinessRuleException("BR08", "Chỉ cập nhật được kế hoạch đang chạy.");
        if (input.StartDate != plan.StartDate || input.EndDate != plan.EndDate)
            plan.ChangePeriod(input.StartDate, input.EndDate);
        plan.Rename(input.Name, input.Note);
        plan.SetPriority(input.Priority);
        LoadHabits(work, session, input);
        Sync(plan, input,
            canRemove: planHabit => work.Occurrences.CountRecorded(planHabit.Id) == 0);
        work.Plans.Update(plan);
        work.Occurrences.DeleteUnrecorded(plan.Id, now);

        var kept = work.Occurrences
            .Search(session.UserId, new OccurrenceFilter(From: DateOnly.FromDateTime(now), PlanId: plan.Id))
            .Where(r => r.Occurrence.DueAt >= now)
            .ToList();
        var keptKeys = kept.Select(r => (r.Occurrence.PlanHabitId, r.Occurrence.DueAt)).ToHashSet();
        var schedule = plan.GenerateSchedule(now)
            .Where(s => !keptKeys.Contains((s.Source.Id, s.Occurrence.DueAt)))
            .ToList();
        EnsureNoConflict(work, session, plan, schedule, kept);
        work.Occurrences.AddRange(schedule.Select(s => s.Occurrence));
        work.Commit();
    }

    /// <summary>Dạng nhập của một kế hoạch đã lưu (để form sửa rồi gửi lại).</summary>
    public static PlanInput ToInput(Plan plan) => new(plan.Id, plan.Name, plan.StartDate, plan.EndDate, plan.Note,
        plan.Habits.Select(h => new PlanHabitInput(h.HabitId, h.TargetValue, h.Rule.ToSpec(), h.StartTime, h.DurationMinutes,
            h.ReminderMinutesBefore, h.ScheduleStartDate)).ToList(), plan.Priority);

    /// <summary>
    /// Đặt (hoặc đổi) lịch của một thói quen trong kế hoạch: Nháp thì lưu nháp, Đang chạy thì đi qua UC04
    /// (giữ lịch sử, sinh lại lượt tương lai). Dùng cho thao tác "đặt lịch" ngay trong form thói quen.
    /// </summary>
    public void ScheduleHabit(UserSession session, int planId, PlanHabitInput schedule)
    {
        var plan = Get(session, planId);
        var input = ToInput(plan);
        var habits = input.Habits.Where(h => h.HabitId != schedule.HabitId).Append(schedule).ToList();
        Save(session, plan.Status, input with { Habits = habits });
    }

    public void UnscheduleHabit(UserSession session, int planId, int habitId)
    {
        var plan = Get(session, planId);
        var input = ToInput(plan);
        Save(session, plan.Status, input with { Habits = input.Habits.Where(h => h.HabitId != habitId).ToList() });
    }

    private void Save(UserSession session, PlanStatus status, PlanInput input)
    {
        if (status == PlanStatus.Draft)
            SaveDraft(session, input);
        else if (status == PlanStatus.Active)
            UpdateActive(session, input);
        else
            throw new BusinessRuleException("BR08", $"Mục tiêu đã {status.ToVietnamese().ToLowerInvariant()}, không thể đổi lịch.");
    }

    public void Complete(UserSession session, int planId) => Close(session, planId, plan => plan.Complete());

    public void Cancel(UserSession session, int planId) => Close(session, planId, plan => plan.Cancel());

    /// <summary>Kết thúc kế hoạch: lượt tương lai chưa ghi nhận bị xóa, lịch sử giữ nguyên.</summary>
    private void Close(UserSession session, int planId, Action<Plan> transition)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var plan = Load(work, session, planId);
        transition(plan);
        work.Plans.Update(plan);
        work.Occurrences.DeleteUnrecorded(plan.Id, clock.Now);
        work.Commit();
    }

    private static Plan Load(IUnitOfWork work, UserSession session, int planId) =>
        Access.Owned(work.Plans.FindById(planId), p => p.UserId, session, "kế hoạch");

    private static Dictionary<int, Habit> LoadHabits(IUnitOfWork work, UserSession session, PlanInput input)
    {
        var habits = input.Habits.Select(h => h.HabitId).Distinct()
            .ToDictionary(id => id, id => HabitService.Load(work, session, id));
        var archived = habits.Values.FirstOrDefault(h => h.IsArchived);
        if (archived is not null)
            throw new BusinessRuleException("BR09", $"Thói quen \"{archived.Name}\" đã lưu trữ, không thể đưa vào kế hoạch.");
        return habits;
    }

    /// <summary>Đưa aggregate về đúng danh sách thói quen trên form (đã kiểm quyền bằng LoadHabits): bỏ dòng đã xóa, sửa dòng cũ, thêm dòng mới.</summary>
    private void Sync(Plan plan, PlanInput input, Func<PlanHabit, bool> canRemove)
    {
        var wanted = input.Habits.Select(h => h.HabitId).ToHashSet();
        foreach (var removed in plan.Habits.Where(h => !wanted.Contains(h.HabitId)).ToList())
        {
            if (!canRemove(removed))
                throw new BusinessRuleException("BR07",
                    "Thói quen đã có kết quả ghi nhận trong kế hoạch nên không thể bỏ ra; hãy hoàn tất kế hoạch và lập kế hoạch mới.");
            plan.RemoveHabit(removed.HabitId);
        }
        foreach (var row in input.Habits)
        {
            var rule = rules.Create(row.Recurrence);
            PlanHabit.ValidateStartDate(row.ScheduleStartDate, plan.StartDate, plan.EndDate);
            if (plan.Habits.FirstOrDefault(h => h.HabitId == row.HabitId) is { } existing)
                existing.Reconfigure(row.TargetValue, rule, row.StartTime, row.DurationMinutes, row.ReminderMinutesBefore, row.ScheduleStartDate);
            else
                plan.AddHabit(new PlanHabit(row.HabitId, row.TargetValue, rule, row.StartTime,
                    row.DurationMinutes, row.ReminderMinutesBefore, row.ScheduleStartDate));
        }
    }

    private static void EnsureNoConflict(IUnitOfWork work, UserSession session, Plan plan,
        IReadOnlyList<ScheduledOccurrence> schedule, IReadOnlyList<OccurrenceRecord> kept)
    {
        var names = plan.Habits.ToDictionary(h => h.HabitId, h => HabitService.Load(work, session, h.HabitId).Name);
        ScheduleConflictDetector.EnsureNone(
            ExistingSlots(work, session, schedule, plan.Id).Concat(kept.Select(r => r.Slot)),
            schedule.Select(s => s.Slot(names[s.Source.HabitId])));
    }

    /// <summary>Khung giờ của các kế hoạch đang chạy khác trong khoảng thời gian của lịch mới (nới 1 ngày hai đầu cho lượt vắt qua nửa đêm).</summary>
    private static IEnumerable<TimeSlot> ExistingSlots(IUnitOfWork work, UserSession session,
        IReadOnlyList<ScheduledOccurrence> schedule, int? excludePlanId)
    {
        if (schedule.Count == 0)
            return [];
        var from = DateOnly.FromDateTime(schedule.Min(s => s.Occurrence.DueAt)).AddDays(-1);
        var to = DateOnly.FromDateTime(schedule.Max(s => s.Occurrence.DueAt)).AddDays(1);
        return work.Occurrences
            .Search(session.UserId, new OccurrenceFilter(from, to, PlanStatuses: ActiveOnly, ExcludePlanId: excludePlanId))
            .Select(r => r.Slot);
    }
}
