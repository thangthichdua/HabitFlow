using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>BR05 (streak theo lịch), BR06 (tỷ lệ đúng mẫu số).</summary>
public class StatisticsTests
{
    private const OccurrenceStatus Done = OccurrenceStatus.Done;
    private const OccurrenceStatus Missed = OccurrenceStatus.Missed;
    private const OccurrenceStatus Pending = OccurrenceStatus.Pending;

    [Fact]
    public void TC40_MonWedFri_DoneMonAndWed_StreakIsTwoOnThursday()
    {
        var occurrences = new[]
        {
            Occurrence(At(2026, 11, 30, 21), status: Done),
            Occurrence(At(2026, 12, 2, 21), status: Done),
            Occurrence(At(2026, 12, 4, 21))
        };

        var streak = StreakCalculator.Calculate(occurrences, At(2026, 12, 3, 10));

        Assert.Equal(new StreakResult(2, 2), streak);
    }

    [Theory]
    [InlineData(new[] { Done, Missed, Done, Done }, 2, 2)]
    [InlineData(new[] { Done, Done, Done, Missed }, 0, 3)]
    [InlineData(new[] { Missed, Missed }, 0, 0)]
    public void TC41_MissedOccurrence_BreaksStreak(OccurrenceStatus[] statuses, int current, int longest)
    {
        var occurrences = statuses.Select((s, i) => Occurrence(At(2026, 11, 1 + i, 6), status: s));

        var streak = StreakCalculator.Calculate(occurrences, At(2026, 11, 30, 12));

        Assert.Equal(new StreakResult(current, longest), streak);
    }

    [Fact]
    public void TC42_OpenPendingIsIgnored_ExpiredPendingBreaks()
    {
        var now = At(2026, 11, 30, 12);
        var withOpenYesterday = new[] { Occurrence(At(2026, 11, 28, 6), status: Done), Occurrence(At(2026, 11, 29, 6)) };
        var withExpired = new[]
        {
            Occurrence(At(2026, 11, 26, 6), status: Done),
            Occurrence(At(2026, 11, 27, 6)),             // hết hạn ghi bù vào 30/11
            Occurrence(At(2026, 11, 28, 6), status: Done)
        };

        Assert.Equal(new StreakResult(1, 1), StreakCalculator.Calculate(withOpenYesterday, now));
        Assert.Equal(new StreakResult(1, 1), StreakCalculator.Calculate(withExpired, now));
    }

    [Fact]
    public void TC43_Rate_CountsDueAndEarlyDone_ExcludesFuturePending()
    {
        var now = At(2026, 11, 30, 12);
        var occurrences = new[]
        {
            Occurrence(At(2026, 11, 28, 6), status: Done),
            Occurrence(At(2026, 11, 29, 6), status: Done),
            Occurrence(At(2026, 11, 30, 6), status: Missed),
            Occurrence(At(2026, 11, 30, 21), status: Done, bonus: 1),  // xong sớm trước giờ hẹn
            Occurrence(At(2026, 12, 1, 6))                              // tương lai
        };

        var stats = CompletionStats.Of(occurrences, now);

        Assert.Equal(new CompletionStats(4, 3, 1), stats);
        Assert.Equal(75.0m, stats.Rate);
    }

    [Fact]
    public void TC44_Rate_NoDueOccurrences_ShowsNoData()
    {
        var stats = CompletionStats.Of([Occurrence(At(2026, 12, 1, 6))], At(2026, 11, 30, 12));

        Assert.Null(stats.Rate);
        Assert.Equal("Chưa có dữ liệu", stats.RateText);
    }

    [Fact]
    public void TC44b_Rate_RoundsHalfAwayFromZeroToOneDecimal()
    {
        Assert.Equal(66.7m, new CompletionStats(3, 2, 0).Rate);
        Assert.Equal("66,7%", new CompletionStats(3, 2, 0).RateText);
    }
}
