using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>BR01 (giới hạn sinh lượt), BR07 (giữ lịch sử), BR08 (máy trạng thái kế hoạch).</summary>
public class PlanTests
{
    [Fact]
    public void TC15_Duration_LongerThanGapBetweenRepeats_IsRejected()
    {
        var error = Assert.Throws<ValidationException>(() =>
            PlanHabit(rule: Every(1, IntervalUnit.Hour), duration: 90));

        Assert.Equal(nameof(Domain.PlanHabit.DurationMinutes), error.Field);
    }

    [Fact]
    public void TC16_Reminder_MustBeShorterThanGap()
    {
        var hourly = Every(1, IntervalUnit.Hour);

        var error = Assert.Throws<ValidationException>(() => PlanHabit(rule: hourly, reminder: 60));
        var accepted = PlanHabit(rule: hourly, reminder: 59);

        Assert.Equal(nameof(Domain.PlanHabit.ReminderMinutesBefore), error.Field);
        Assert.Equal(59, accepted.ReminderMinutesBefore);
    }

    [Fact]
    public void TC17_OccurrenceCap_AllowsExactly3000_RejectsMore()
    {
        var hourly = PlanHabit(rule: Every(1, IntervalUnit.Hour), hour: 0);

        // 01/12/2026 → 04/04/2027 = 125 ngày × 24 = 3000 lượt; thêm 1 ngày = 3024.
        var atLimit = hourly.GenerateOccurrences(Day(2026, 12, 1), Day(2027, 4, 4));
        var error = Assert.Throws<BusinessRuleException>(() =>
            hourly.GenerateOccurrences(Day(2026, 12, 1), Day(2027, 4, 5)));

        Assert.Equal(3000, atLimit.Count);
        Assert.Equal("BR01", error.Rule);
    }

    [Fact]
    public void TC18_ChangingTarget_DoesNotRewriteGeneratedOccurrences()
    {
        var planHabit = PlanHabit(target: 20m);
        var before = planHabit.GenerateOccurrences(Day(2026, 12, 1), Day(2026, 12, 2));

        planHabit.Reconfigure(30m, planHabit.Rule, planHabit.StartTime, planHabit.DurationMinutes, null);
        var after = planHabit.GenerateOccurrences(Day(2026, 12, 1), Day(2026, 12, 2));

        Assert.All(before, o => Assert.Equal(20m, o.TargetSnapshot));
        Assert.All(after, o => Assert.Equal(30m, o.TargetSnapshot));
    }

    [Fact]
    public void TC19_RegenerateForActivePlan_KeepsOnlyOccurrencesFromNow()
    {
        var planHabit = PlanHabit();

        var future = planHabit.GenerateOccurrences(Day(2026, 12, 1), Day(2026, 12, 5), notBefore: At(2026, 12, 3, 6, 1));

        Assert.Equal([At(2026, 12, 4, 6), At(2026, 12, 5, 6)], future.Select(o => o.DueAt));
    }

    [Fact]
    public void TC20_Activate_DraftWithHabit_BecomesActive()
    {
        var plan = Plan(PlanStatus.Draft, PlanHabit());

        plan.Activate();

        Assert.Equal(PlanStatus.Active, plan.Status);
    }

    [Fact]
    public void TC21_Activate_WithoutHabits_IsRejected()
    {
        var plan = Plan();

        var error = Assert.Throws<BusinessRuleException>(plan.Activate);

        Assert.Equal("BR08", error.Rule);
        Assert.Equal(PlanStatus.Draft, plan.Status);
    }

    public static TheoryData<PlanStatus, Action<Plan>> ForbiddenTransitions => new()
    {
        { PlanStatus.Draft, p => p.Complete() },
        { PlanStatus.Completed, p => p.Cancel() },
        { PlanStatus.Cancelled, p => p.Activate() },
        { PlanStatus.Active, p => p.Activate() }
    };

    [Theory]
    [MemberData(nameof(ForbiddenTransitions))]
    public void TC22_ForbiddenTransition_IsBlockedByGuard(PlanStatus from, Action<Plan> transition)
    {
        var plan = Plan(from, PlanHabit());

        Assert.Throws<InvalidStateTransitionException>(() => transition(plan));
        Assert.Equal(from, plan.Status);
    }

    [Fact]
    public void TC23_Period_MustBeOrderedAndAtMostFiveYears()
    {
        var reversed = Assert.Throws<ValidationException>(() => new Plan(1, "KH", Day(2026, 12, 31), Day(2026, 12, 1)));
        var tooLong = Assert.Throws<ValidationException>(() => new Plan(1, "KH", Day(2026, 12, 1), Day(2031, 12, 2)));
        var fiveYears = new Plan(1, "KH", Day(2026, 12, 1), Day(2031, 12, 1));

        Assert.Equal("EndDate", reversed.Field);
        Assert.Equal("EndDate", tooLong.Field);
        Assert.Equal(Day(2031, 12, 1), fiveYears.EndDate);
    }

    [Fact]
    public void TC24_AddingSameHabitTwice_IsRejected()
    {
        var plan = Plan(PlanStatus.Draft, PlanHabit(habitId: 7));

        Assert.Throws<BusinessRuleException>(() => plan.AddHabit(PlanHabit(habitId: 7, hour: 9)));
        Assert.Single(plan.Habits);
    }

    [Fact]
    public void TC25_CancelledPlan_RejectsResults_CompletedPlanStillAcceptsCatchUp()
    {
        Assert.Throws<BusinessRuleException>(Plan(PlanStatus.Cancelled, PlanHabit()).EnsureAcceptsResults);
        Plan(PlanStatus.Completed, PlanHabit()).EnsureAcceptsResults();
    }

    [Fact]
    public void TC26_PeriodChange_OnActivePlan_IsRejected()
    {
        var plan = Plan(PlanStatus.Active, PlanHabit());

        var error = Assert.Throws<BusinessRuleException>(() => plan.ChangePeriod(Day(2026, 12, 1), Day(2027, 1, 31)));

        Assert.Equal("BR08", error.Rule);
    }

    [Fact]
    public void TC27_Schedule_CombinesAllHabitsOfPlan()
    {
        var plan = Plan(PlanStatus.Draft,
            PlanHabit(habitId: 1),
            PlanHabit(habitId: 2, rule: new WeekdayRecurrence([DayOfWeek.Monday]), hour: 21));

        var schedule = plan.GenerateSchedule();

        // 31 lượt hằng ngày + 4 Thứ Hai trong tháng 12/2026 (7, 14, 21, 28).
        Assert.Equal(35, schedule.Count);
    }
}
