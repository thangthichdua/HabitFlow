using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.DAL;

/// <summary>Lưu aggregate Plan: Plans + PlanHabits + PlanHabitWeekdays. Đọc 3 truy vấn cho mọi kế hoạch (không N+1).</summary>
internal sealed class PlanRepository(DbSession db, RecurrenceRuleFactory rules) : IPlanRepository
{
    private const string SelectPlans = "SELECT PlanId, UserId, Name, Note, StartDate, EndDate, Status, Priority FROM Plans";

    public IReadOnlyList<Plan> ListByUser(int userId) =>
        Load(db.Query<PlanRow>($"{SelectPlans} WHERE UserId = @userId ORDER BY StartDate DESC, PlanId DESC", new { userId }));

    public Plan? FindById(int id) =>
        Load(db.Query<PlanRow>($"{SelectPlans} WHERE PlanId = @id", new { id })).FirstOrDefault();

    public void Add(Plan plan)
    {
        plan.Id = db.Insert(
            """
            INSERT INTO Plans (UserId, Name, Note, StartDate, EndDate, Status, Priority, CreatedAt, UpdatedAt)
            VALUES (@UserId, @Name, @Note, @StartDate, @EndDate, @Status, @Priority, @Stamp, @Stamp)
            """, Args(plan));
        foreach (var planHabit in plan.Habits)
            Insert(plan.Id, planHabit);
    }

    public void Update(Plan plan)
    {
        db.Execute(
            """
            UPDATE Plans SET Name = @Name, Note = @Note, StartDate = @StartDate, EndDate = @EndDate, Status = @Status, Priority = @Priority, UpdatedAt = @Stamp
            WHERE PlanId = @Id
            """, Args(plan));
        var keep = plan.Habits.Where(h => h.Id > 0).Select(h => h.Id).ToList();
        db.Execute("DELETE FROM PlanHabits WHERE PlanId = @PlanId AND PlanHabitId NOT IN @keep", new { PlanId = plan.Id, keep });
        foreach (var planHabit in plan.Habits)
        {
            if (planHabit.Id == 0)
            {
                Insert(plan.Id, planHabit);
                continue;
            }
            db.Execute(
                """
                UPDATE PlanHabits SET TargetValue = @TargetValue, RecurrenceKind = @Kind, IntervalValue = @IntervalValue,
                       IntervalUnit = @IntervalUnit, MonthDay = @MonthDay, StartTime = @StartTime, ScheduleStartDate = @ScheduleStartDate,
                       DurationMinutes = @DurationMinutes, ReminderMinutesBefore = @ReminderMinutesBefore
                WHERE PlanHabitId = @Id
                """, HabitArgs(plan.Id, planHabit));
            SaveWeekdays(planHabit);
        }
    }

    private void Insert(int planId, PlanHabit planHabit)
    {
        planHabit.PlanId = planId;
        planHabit.Id = db.Insert(
            """
            INSERT INTO PlanHabits (PlanId, HabitId, TargetValue, RecurrenceKind, IntervalValue, IntervalUnit, MonthDay,
                                    StartTime, DurationMinutes, ReminderMinutesBefore, ScheduleStartDate)
            VALUES (@PlanId, @HabitId, @TargetValue, @Kind, @IntervalValue, @IntervalUnit, @MonthDay,
                    @StartTime, @DurationMinutes, @ReminderMinutesBefore, @ScheduleStartDate)
            """, HabitArgs(planId, planHabit));
        SaveWeekdays(planHabit);
    }

    private void SaveWeekdays(PlanHabit planHabit)
    {
        db.Execute("DELETE FROM PlanHabitWeekdays WHERE PlanHabitId = @Id", new { planHabit.Id });
        foreach (var day in planHabit.Rule.ToSpec().Weekdays ?? [])
            db.Execute("INSERT INTO PlanHabitWeekdays (PlanHabitId, DayOfWeek) VALUES (@Id, @day)", new { planHabit.Id, day = (int)day });
    }

    private List<Plan> Load(List<PlanRow> plans)
    {
        if (plans.Count == 0)
            return [];
        var planIds = plans.Select(p => p.PlanId).ToList();
        var habits = db.Query<HabitRow>("SELECT * FROM PlanHabits WHERE PlanId IN @planIds ORDER BY PlanHabitId", new { planIds });
        var weekdays = db.Query<(int PlanHabitId, int DayOfWeek)>(
                "SELECT w.PlanHabitId, w.DayOfWeek FROM PlanHabitWeekdays w JOIN PlanHabits ph ON ph.PlanHabitId = w.PlanHabitId WHERE ph.PlanId IN @planIds",
                new { planIds })
            .ToLookup(w => w.PlanHabitId, w => (DayOfWeek)w.DayOfWeek);
        var habitsByPlan = habits.ToLookup(h => h.PlanId, h => PlanHabit.Restore(h.PlanHabitId, h.PlanId, h.HabitId, h.TargetValue,
            rules.Create(new RecurrenceSpec(h.RecurrenceKind, h.IntervalValue,
                h.IntervalUnit is null ? null : Sql.EnumOf<IntervalUnit>(h.IntervalUnit), h.MonthDay, weekdays[h.PlanHabitId].ToList())),
            Sql.TimeOf(h.StartTime), h.DurationMinutes, h.ReminderMinutesBefore,
            h.ScheduleStartDate is null ? null : Sql.DateOf(h.ScheduleStartDate)));
        return plans.Select(p => Plan.Restore(p.PlanId, p.UserId, p.Name, p.Note, Sql.DateOf(p.StartDate), Sql.DateOf(p.EndDate),
            Sql.EnumOf<PlanStatus>(p.Status), habitsByPlan[p.PlanId], Sql.EnumOf<PlanPriority>(p.Priority))).ToList();
    }

    private static object Args(Plan p) => new
    {
        p.Id, p.UserId, p.Name, p.Note, StartDate = Sql.Text(p.StartDate), EndDate = Sql.Text(p.EndDate),
        Status = p.Status.ToString(), Priority = p.Priority.ToString(), Stamp = Sql.Text(DateTime.Now)
    };

    private static object HabitArgs(int planId, PlanHabit h)
    {
        var spec = h.Rule.ToSpec();
        return new
        {
            h.Id, PlanId = planId, h.HabitId, h.TargetValue, spec.Kind, spec.IntervalValue, IntervalUnit = spec.IntervalUnit?.ToString(),
            spec.MonthDay, StartTime = Sql.Text(h.StartTime), h.DurationMinutes, h.ReminderMinutesBefore,
            ScheduleStartDate = h.ScheduleStartDate is { } day ? Sql.Text(day) : null
        };
    }

    private sealed class PlanRow
    {
        public int PlanId { get; init; }
        public int UserId { get; init; }
        public string Name { get; init; } = "";
        public string? Note { get; init; }
        public string StartDate { get; init; } = "";
        public string EndDate { get; init; } = "";
        public string Status { get; init; } = "";
        public string Priority { get; init; } = nameof(PlanPriority.Medium);
    }

    private sealed class HabitRow
    {
        public int PlanHabitId { get; init; }
        public int PlanId { get; init; }
        public int HabitId { get; init; }
        public decimal TargetValue { get; init; }
        public string RecurrenceKind { get; init; } = "";
        public decimal? IntervalValue { get; init; }
        public string? IntervalUnit { get; init; }
        public int? MonthDay { get; init; }
        public string StartTime { get; init; } = "";
        public string? ScheduleStartDate { get; init; }
        public int DurationMinutes { get; init; }
        public int? ReminderMinutesBefore { get; init; }
    }
}
