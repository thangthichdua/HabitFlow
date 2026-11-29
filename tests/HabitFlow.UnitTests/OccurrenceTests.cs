using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>BR03 (hoàn thành), BR04 (thưởng sớm, ghi bù), BR11 (nhắc).</summary>
public class OccurrenceTests
{
    private static readonly DateTime Due = At(2026, 11, 30, 21);

    [Theory]
    [InlineData(20, OccurrenceStatus.Done)]
    [InlineData(19.99, OccurrenceStatus.Pending)]
    [InlineData(25, OccurrenceStatus.Done)]
    [InlineData(0, OccurrenceStatus.Pending)]
    public void TC28_Completion_IsReachedAtTargetBoundary(double actual, OccurrenceStatus expected)
    {
        var occurrence = Occurrence(Due, target: 20m);

        occurrence.RecordResult((decimal)actual, At(2026, 11, 30, 22));

        Assert.Equal(expected, occurrence.Status);
    }

    [Theory]
    [InlineData(20, 59, 1)]   // trước giờ hẹn 1 phút
    [InlineData(21, 0, 0)]    // đúng giờ hẹn: không thưởng
    [InlineData(23, 59, 0)]
    public void TC29_Bonus_OnlyWhenDoneBeforeDueTimeSameDay(int hour, int minute, int expectedBonus)
    {
        var occurrence = Occurrence(Due);

        occurrence.RecordResult(20m, At(2026, 11, 30, hour, minute));

        Assert.Equal(OccurrenceStatus.Done, occurrence.Status);
        Assert.Equal(expectedBonus, occurrence.BonusPoints);
    }

    [Fact]
    public void TC30_RecordingTomorrowsOccurrence_IsRejected()
    {
        var tomorrow = Occurrence(At(2026, 12, 1, 6));

        var error = Assert.Throws<BusinessRuleException>(() => tomorrow.RecordResult(20m, At(2026, 11, 30, 23, 59)));

        Assert.Equal("BR04", error.Rule);
        Assert.Equal(OccurrenceStatus.Pending, tomorrow.Status);
    }

    [Fact]
    public void TC31_CatchUp_AllowedForTwoDays_NoBonus_RejectedOnThirdDay()
    {
        var twoDaysAgo = Occurrence(At(2026, 11, 28, 6));
        var threeDaysAgo = Occurrence(At(2026, 11, 27, 6));
        var now = At(2026, 11, 30, 8);

        twoDaysAgo.RecordResult(20m, now);

        Assert.Equal(OccurrenceStatus.Done, twoDaysAgo.Status);
        Assert.Equal(0, twoDaysAgo.BonusPoints);
        Assert.Throws<BusinessRuleException>(() => threeDaysAgo.RecordResult(20m, now));
    }

    [Fact]
    public void TC32_NegativeActual_IsRejected()
    {
        var error = Assert.Throws<ValidationException>(() => Occurrence(Due).RecordResult(-1m, At(2026, 11, 30, 22)));

        Assert.Equal("ActualValue", error.Field);
    }

    [Fact]
    public void TC33_Correction_LoweringResult_RevokesDoneAndBonus_RaisingKeepsOriginal()
    {
        var lowered = Occurrence(Due);
        lowered.RecordResult(20m, At(2026, 11, 30, 20));
        lowered.RecordResult(10m, At(2026, 11, 30, 22));

        var raised = Occurrence(Due);
        raised.RecordResult(20m, At(2026, 11, 30, 20));
        raised.RecordResult(30m, At(2026, 12, 1, 9));

        Assert.Equal((OccurrenceStatus.Pending, 0, (DateTime?)null), (lowered.Status, lowered.BonusPoints, lowered.CompletedAt));
        Assert.Equal((OccurrenceStatus.Done, 1, (DateTime?)At(2026, 11, 30, 20)), (raised.Status, raised.BonusPoints, raised.CompletedAt));
    }

    [Fact]
    public void TC34_CloseIfOverdue_MissesOnlyAfterCatchUpWindow()
    {
        var now = At(2026, 11, 30, 0, 1);
        var expired = Occurrence(At(2026, 11, 27, 23));
        var stillOpen = Occurrence(At(2026, 11, 28, 6));
        var done = Occurrence(At(2026, 11, 20, 6), status: OccurrenceStatus.Done);

        Assert.True(expired.CloseIfOverdue(now));
        Assert.False(stillOpen.CloseIfOverdue(now));
        Assert.False(done.CloseIfOverdue(now));
        Assert.Equal(OccurrenceStatus.Missed, expired.Status);
        Assert.Equal(OccurrenceStatus.Pending, stillOpen.Status);
    }

    [Theory]
    [InlineData(20, 50, 10, true)]
    [InlineData(20, 49, 10, false)]
    [InlineData(21, 0, 10, false)]
    [InlineData(20, 55, null, false)]
    public void TC35_ShouldRemind_InsideWindowBeforeDueTime(int hour, int minute, int? reminder, bool expected)
    {
        Assert.Equal(expected, Occurrence(Due).ShouldRemind(At(2026, 11, 30, hour, minute), reminder));
    }

    [Fact]
    public void TC35b_ShouldRemind_OnlyOnce()
    {
        var occurrence = Occurrence(Due);
        occurrence.MarkReminded(At(2026, 11, 30, 20, 50));

        Assert.False(occurrence.ShouldRemind(At(2026, 11, 30, 20, 55), 10));
    }
}
