using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>BR01 – sinh lịch đúng quy luật (Strategy RecurrenceRule).</summary>
public class RecurrenceTests
{
    [Fact]
    public void TC01_EveryDay_GeneratesOnePerDayInsidePlan()
    {
        var rule = Every(1, IntervalUnit.Day);

        var result = rule.Occurrences(Day(2026, 12, 1), Day(2026, 12, 5), new TimeOnly(6, 0)).ToList();

        Assert.Equal(
            [At(2026, 12, 1, 6), At(2026, 12, 2, 6), At(2026, 12, 3, 6), At(2026, 12, 4, 6), At(2026, 12, 5, 6)],
            result);
    }

    [Fact]
    public void TC02_EveryOneAndHalfDays_AlternatesMorningAndEvening()
    {
        var rule = Every(1.5m, IntervalUnit.Day);

        var result = rule.Occurrences(Day(2026, 12, 1), Day(2026, 12, 5), new TimeOnly(6, 0)).ToList();

        Assert.Equal([At(2026, 12, 1, 6), At(2026, 12, 2, 18), At(2026, 12, 4, 6), At(2026, 12, 5, 18)], result);
    }

    [Fact]
    public void TC03_EveryMonthFromThe31st_ClampsWithoutDrifting()
    {
        var rule = Every(1, IntervalUnit.Month);

        var result = rule.Occurrences(Day(2027, 1, 31), Day(2027, 4, 30), new TimeOnly(7, 0)).ToList();

        Assert.Equal([At(2027, 1, 31, 7), At(2027, 2, 28, 7), At(2027, 3, 31, 7), At(2027, 4, 30, 7)], result);
    }

    [Fact]
    public void TC04_EveryYearFromLeapDay_UsesFeb28InCommonYears()
    {
        var rule = Every(1, IntervalUnit.Year);

        var result = rule.Occurrences(Day(2028, 2, 29), Day(2033, 2, 28), new TimeOnly(7, 0)).ToList();

        Assert.Equal(
            [At(2028, 2, 29, 7), At(2029, 2, 28, 7), At(2030, 2, 28, 7), At(2031, 2, 28, 7), At(2032, 2, 29, 7), At(2033, 2, 28, 7)],
            result);
    }

    [Fact]
    public void TC05_EveryOneAndHalfYears_StepsEighteenMonths()
    {
        var rule = Every(1.5m, IntervalUnit.Year);

        var result = rule.Occurrences(Day(2027, 1, 1), Day(2030, 12, 31), new TimeOnly(8, 0)).ToList();

        Assert.Equal([At(2027, 1, 1, 8), At(2028, 7, 1, 8), At(2030, 1, 1, 8)], result);
    }

    [Theory]
    [InlineData(1.5, IntervalUnit.Hour, 90, null)]
    [InlineData(0.5, IntervalUnit.Day, 720, null)]
    [InlineData(2, IntervalUnit.Week, 20160, null)]
    [InlineData(3, IntervalUnit.Month, null, 3)]
    [InlineData(1.5, IntervalUnit.Year, null, 18)]
    public void TC06_Interval_NormalizesToWholeSteps(double value, IntervalUnit unit, int? minutes, int? months)
    {
        var interval = new RecurrenceInterval((decimal)value, unit);

        Assert.Equal(minutes, interval.StepMinutes);
        Assert.Equal(months, interval.StepMonths);
    }

    [Theory]
    [InlineData(0, IntervalUnit.Day)]
    [InlineData(-1, IntervalUnit.Hour)]
    [InlineData(1.005, IntervalUnit.Hour)]   // 60,3 phút
    [InlineData(0.0001, IntervalUnit.Day)]   // 0,144 phút
    [InlineData(1.5, IntervalUnit.Month)]
    [InlineData(1.1, IntervalUnit.Year)]     // 13,2 tháng
    public void TC07_Interval_RejectsNonPositiveOrFractionalSteps(double value, IntervalUnit unit)
    {
        var error = Assert.Throws<ValidationException>(() => new RecurrenceInterval((decimal)value, unit));

        Assert.Equal("Value", error.Field);
    }

    [Fact]
    public void TC08_EveryTwoHours_CrossesMidnight()
    {
        var rule = Every(2, IntervalUnit.Hour);

        var result = rule.Occurrences(Day(2026, 12, 1), Day(2026, 12, 2), new TimeOnly(22, 0)).ToList();

        Assert.Equal(13, result.Count);
        Assert.Equal(At(2026, 12, 2, 0), result[1]);
        Assert.Equal(At(2026, 12, 2, 22), result[^1]);
    }

    [Fact]
    public void TC09_Weekdays_StartingMidWeek_OnlyPicksSelectedDays()
    {
        var rule = new WeekdayRecurrence([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);

        var result = rule.Occurrences(Day(2026, 12, 3), Day(2026, 12, 13), new TimeOnly(21, 0)).ToList();

        Assert.Equal([At(2026, 12, 4, 21), At(2026, 12, 7, 21), At(2026, 12, 9, 21), At(2026, 12, 11, 21)], result);
    }

    [Fact]
    public void TC10_Weekdays_Empty_IsRejected()
    {
        var error = Assert.Throws<ValidationException>(() => new WeekdayRecurrence([]));

        Assert.Equal("Weekdays", error.Field);
    }

    [Fact]
    public void TC11_MonthlyDay31_UsesLastDayOfShortMonths()
    {
        var rule = new MonthlyDayRecurrence(31);

        var result = rule.Occurrences(Day(2027, 1, 1), Day(2027, 4, 30), new TimeOnly(8, 0)).ToList();

        Assert.Equal([At(2027, 1, 31, 8), At(2027, 2, 28, 8), At(2027, 3, 31, 8), At(2027, 4, 30, 8)], result);
    }

    [Fact]
    public void TC11b_MonthlyDay_SkipsDayBeforePlanStart()
    {
        var rule = new MonthlyDayRecurrence(15);

        var result = rule.Occurrences(Day(2027, 1, 20), Day(2027, 3, 20), new TimeOnly(8, 0)).ToList();

        Assert.Equal([At(2027, 2, 15, 8), At(2027, 3, 15, 8)], result);
    }

    [Theory]
    [InlineData(new[] { DayOfWeek.Monday, DayOfWeek.Tuesday }, 1440)]
    [InlineData(new[] { DayOfWeek.Monday }, 10080)]
    [InlineData(new[] { DayOfWeek.Monday, DayOfWeek.Friday }, 4320)]  // T6 → T2 qua cuối tuần = 3 ngày
    public void TC12_Weekdays_MinimumGap_IncludesWrapAroundWeekend(DayOfWeek[] days, int expectedMinutes)
    {
        Assert.Equal(expectedMinutes, new WeekdayRecurrence(days).MinimumGapMinutes);
    }

    [Fact]
    public void TC13_Describe_UsesVietnameseLabels()
    {
        Assert.Equal("T2, T6, CN", new WeekdayRecurrence([DayOfWeek.Friday, DayOfWeek.Sunday, DayOfWeek.Monday]).Describe());
        Assert.Equal("Mỗi 1,5 ngày", Every(1.5m, IntervalUnit.Day).Describe());
        Assert.Equal("Ngày 15 hằng tháng", new MonthlyDayRecurrence(15).Describe());
    }

    [Fact]
    public void TC14_Factory_RebuildsRuleFromSpec_AndAcceptsNewKinds()
    {
        var factory = RecurrenceRuleFactory.CreateDefault()
            .Register("Fortnight", _ => Every(2, IntervalUnit.Week));
        var original = new WeekdayRecurrence([DayOfWeek.Tuesday, DayOfWeek.Thursday]);

        var rebuilt = factory.Create(original.ToSpec());
        var fortnight = factory.Create(new RecurrenceSpec("Fortnight"));

        Assert.Equal(original.Describe(), rebuilt.Describe());
        Assert.Equal("Mỗi 2 tuần", fortnight.Describe());
        Assert.Throws<ValidationException>(() => factory.Create(new RecurrenceSpec("Unknown")));
        Assert.Throws<InvalidOperationException>(() => factory.Register(IntervalRecurrence.KindKey, _ => original));
    }
}
