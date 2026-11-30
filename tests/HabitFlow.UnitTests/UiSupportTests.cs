using HabitFlow.BLL;
using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>Thuộc tính bổ sung cho giao diện mới: biểu tượng/mô tả thói quen, mức ưu tiên mục tiêu, cách diễn giải tần suất.</summary>
public class UiSupportTests
{
    [Fact]
    public void TC51_HabitIcon_DefaultsToStar_AcceptsKeys_RejectsBadKeysAndLongDescription()
    {
        var habit = new Habit(Category(), "Chạy bộ", "phút", 30, At(2026, 11, 30));
        Assert.Equal(Habit.DefaultIcon, habit.Icon);
        Assert.Null(habit.Description);

        habit.Describe(" RUN ", "  Chạy   nhẹ  ");
        Assert.Equal("run", habit.Icon);
        Assert.Equal("Chạy nhẹ", habit.Description);

        Assert.Throws<ValidationException>(() => habit.Describe("chạy bộ", null));        // có dấu và khoảng trắng
        Assert.Throws<ValidationException>(() => habit.Describe(new string('a', 31), null)); // quá 30 ký tự
        var ex = Assert.Throws<ValidationException>(() => habit.Describe("run", new string('x', 201)));
        Assert.Equal("Description", ex.Field);
        habit.Describe("run", new string('x', 200));                                        // biên trên hợp lệ
    }

    [Fact]
    public void TC52_PlanPriority_EditableOnlyWhileDraftOrActive()
    {
        var plan = Plan(PlanStatus.Draft);
        Assert.Equal(PlanPriority.Medium, plan.Priority);
        plan.SetPriority(PlanPriority.High);
        Assert.Equal(PlanPriority.High, plan.Priority);

        Assert.Throws<ValidationException>(() => plan.SetPriority((PlanPriority)9));
        var done = Plan(PlanStatus.Completed);
        Assert.Throws<BusinessRuleException>(() => done.SetPriority(PlanPriority.Low));
        Assert.Equal("Cao", PlanPriority.High.ToVietnamese());
    }

    [Fact]
    public void TC61_Quantities_CappedAtOneMillion_SoRealColumnsAlwaysReadBack()
    {
        // K3: decimal.MaxValue lưu vào cột REAL bị làm tròn lên, đọc lại vượt phạm vi decimal → trang crash. Chặn từ Domain.
        var habit = new Habit(Category(), "Đi bộ", "bước", Quantity.Max, At(2026, 11, 30));
        Assert.Equal(1_000_000m, habit.DefaultTarget);
        Assert.Equal("DefaultTarget", Assert.Throws<ValidationException>(() => habit.Update("Đi bộ", "bước", Quantity.Max + 0.01m)).Field);
        Assert.Throws<ValidationException>(() => new Habit(Category(), "Lớn", "lần", decimal.MaxValue, At(2026, 11, 30)));

        Assert.Equal("TargetValue", Assert.Throws<ValidationException>(() => PlanHabit(target: Quantity.Max + 1)).Field);
        var occurrence = Occurrence(At(2026, 11, 30, 6));
        Assert.Equal("ActualValue", Assert.Throws<ValidationException>(() => occurrence.RecordResult(Quantity.Max + 0.01m, At(2026, 11, 30, 7))).Field);
        occurrence.RecordResult(Quantity.Max, At(2026, 11, 30, 7));
        Assert.Equal(OccurrenceStatus.Done, occurrence.Status);
    }

    [Theory]
    [InlineData(1, IntervalUnit.Day, "Hằng ngày")]
    [InlineData(1, IntervalUnit.Week, "Hằng tuần")]
    [InlineData(1.5, IntervalUnit.Day, "Mỗi 1,5 ngày")]
    [InlineData(2, IntervalUnit.Hour, "Mỗi 2 giờ")]
    public void TC53_Frequency_ReadsNaturally_ForIntervals(decimal value, IntervalUnit unit, string expected) =>
        Assert.Equal(expected, ReportService.Frequency(Every(value, unit)));

    [Fact]
    public void TC53b_Frequency_AllSevenWeekdaysIsDaily_OtherwiseListsDays()
    {
        Assert.Equal("Hằng ngày", ReportService.Frequency(new WeekdayRecurrence(Enum.GetValues<DayOfWeek>())));
        Assert.Equal("T2, T4, T6", ReportService.Frequency(new WeekdayRecurrence([DayOfWeek.Friday, DayOfWeek.Monday, DayOfWeek.Wednesday])));
        Assert.Equal("Ngày 31 hằng tháng", ReportService.Frequency(new MonthlyDayRecurrence(31)));
    }
}
