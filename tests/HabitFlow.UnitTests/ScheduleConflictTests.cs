using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>BR02 – chống trùng lịch.</summary>
public class ScheduleConflictTests
{
    private static TimeSlot Slot(int startHour, int startMinute, int endHour, int endMinute, string label = "Mới") =>
        new(At(2026, 12, 7, startHour, startMinute), At(2026, 12, 7, endHour, endMinute), label);

    private static readonly TimeSlot English = Slot(7, 0, 8, 0, "Học tiếng Anh");

    [Theory]
    [InlineData(7, 59, 8, 30, true)]    // chồng 1 phút
    [InlineData(8, 0, 8, 30, false)]    // chạm mép sau
    [InlineData(6, 30, 7, 0, false)]    // chạm mép trước
    [InlineData(7, 15, 7, 45, true)]    // nằm trong
    [InlineData(6, 0, 9, 0, true)]      // bao trùm
    public void TC36_CandidateAgainstExisting_DetectsOnlyRealOverlap(int sh, int sm, int eh, int em, bool conflict)
    {
        var result = ScheduleConflictDetector.FindFirst([English], [Slot(sh, sm, eh, em)]);

        Assert.Equal(conflict, result is not null);
    }

    [Fact]
    public void TC37_TwoNewSlots_ConflictWithEachOther()
    {
        var result = ScheduleConflictDetector.FindFirst([], [Slot(21, 0, 21, 45, "Đọc sách"), Slot(21, 30, 22, 0, "Thiền")]);

        Assert.NotNull(result);
        Assert.Equal("Thiền", result.Candidate.Label);
        Assert.Equal("Đọc sách", result.Other.Label);
    }

    [Fact]
    public void TC38_EnsureNone_ThrowsBR02WithBothLabels()
    {
        var error = Assert.Throws<ScheduleConflictException>(() =>
            ScheduleConflictDetector.EnsureNone([English], [Slot(7, 30, 8, 0, "Chạy bộ")]));

        Assert.Equal("BR02", error.Rule);
        Assert.Contains("Chạy bộ", error.Message);
        Assert.Contains("Học tiếng Anh", error.Message);
    }

    [Fact]
    public void TC39_ExistingSlotsAlone_NeverReportConflict()
    {
        Assert.Null(ScheduleConflictDetector.FindFirst([English, Slot(9, 0, 10, 0)], []));
    }

    [Fact]
    public void TC39b_ConflictAfterManyNonOverlappingSlots_IsStillFound()
    {
        var day = Enumerable.Range(0, 12).Select(h => Slot(h * 2, 0, h * 2, 30, $"Lượt {h}")).ToList();

        var result = ScheduleConflictDetector.FindFirst(day, [Slot(16, 20, 16, 40, "Chen ngang")]);

        Assert.Equal("Lượt 8", result?.Other.Label);
    }
}
