using HabitFlow.Domain;

namespace HabitFlow.UnitTests;

/// <summary>Dựng dữ liệu test ngắn gọn. Mốc chung: Thứ Hai 30/11/2026.</summary>
internal static class Make
{
    public static DateTime At(int year, int month, int day, int hour = 0, int minute = 0) => new(year, month, day, hour, minute, 0);

    public static DateOnly Day(int year, int month, int day) => new(year, month, day);

    public static IntervalRecurrence Every(decimal value, IntervalUnit unit) => new(new RecurrenceInterval(value, unit));

    public static HabitOccurrence Occurrence(DateTime dueAt, decimal target = 20m,
        OccurrenceStatus status = OccurrenceStatus.Pending, int bonus = 0, int id = 1) =>
        HabitOccurrence.Restore(id, 1, dueAt, target, status, null,
            status == OccurrenceStatus.Done ? dueAt : null, bonus, null);

    public static PlanHabit PlanHabit(int habitId = 1, RecurrenceRule? rule = null, decimal target = 20m,
        int hour = 6, int duration = 30, int? reminder = null) =>
        new(habitId, target, rule ?? Every(1, IntervalUnit.Day), new TimeOnly(hour, 0), duration, reminder);

    public static Plan Plan(PlanStatus status = PlanStatus.Draft, params PlanHabit[] habits) =>
        Domain.Plan.Restore(1, 1, "Tháng 12", null, Day(2026, 12, 1), Day(2026, 12, 31), status, habits);

    public static HabitCategory Category(int id = 1, int userId = 1) => HabitCategory.Restore(id, userId, "Sức khỏe", 1, "#B4561E");
}
