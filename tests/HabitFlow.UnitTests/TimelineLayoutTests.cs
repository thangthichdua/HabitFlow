using HabitFlow.GUI.Views;

namespace HabitFlow.UnitTests;

public class TimelineLayoutTests
{
    [Fact]
    public void ShortBackToBackHabits_KeepTheirTimeAndFullColumn()
    {
        var layout = TimelineLayout.Arrange([(0, 30), (30, 60)]);
        Assert.Equal(2, layout.Count);
        Assert.All(layout, item => Assert.Equal(1, item.ColumnCount));
        Assert.Equal(layout[0].End, layout[1].Start);
    }

    [Fact]
    public void SharedAxis_FoldsOnlyWholeEmptyHours_AndUsesTheSameScaleForBusyMinutes()
    {
        // Các khoảng có thể đến từ các ngày khác nhau trong tuần.
        var axis = new TimelineAxis([(0, 30), (30, 60), (8 * 60 + 55, 9 * 60 + 10), (1439, 1440)]);
        axis.Fit(660, 96, 180, 32);
        Assert.Equal(2, axis.Bands.Count(b => b.Folded));
        Assert.Contains(new TimelineAxis.Band(1, 8), axis.Bands);
        Assert.Contains(new TimelineAxis.Band(10, 23), axis.Bands);
        Assert.Equal(32f, axis.Offset(480) - axis.Offset(60));
        Assert.Equal(axis.Offset(30), axis.Offset(60) / 2);
        Assert.Equal(axis.Offset(15), axis.Offset(550) - axis.Offset(535), 3);
        Assert.Equal(axis.Offset(1), axis.Offset(1440) - axis.Offset(1439), 3);
        Assert.Equal(660f, axis.Height);
    }

    [Fact]
    public void EmptyDay_KeepsAnOrdinaryTimeGrid()
    {
        var axis = new TimelineAxis([]);
        axis.Fit(600, 58, 180, 32);
        Assert.Equal(24, axis.Bands.Count);
        Assert.DoesNotContain(axis.Bands, b => b.Folded);
        Assert.Equal(58 * 24f, axis.Height);
    }

    [Fact]
    public void SeparateGroups_AndTouchingCards_KeepFullWidth()
    {
        var layout = TimelineLayout.Arrange([(0, 49), (29, 78), (120, 169), (169, 218)]);
        Assert.All(layout.Where(item => item.Index >= 2), item =>
        {
            Assert.Equal(1, item.ColumnCount);
            Assert.Equal(0, item.Column);
        });
    }

    [Fact]
    public void ChainedOverlaps_ReuseColumns_AndExpandIntoFreeSpace()
    {
        var layout = TimelineLayout.Arrange([(0, 200), (0, 50), (0, 50), (60, 110)]);
        Assert.All(layout, item => Assert.Equal(3, item.ColumnCount));
        var later = Assert.Single(layout, item => item.Index == 3);
        Assert.Equal(1, later.Column);
        Assert.Equal(2, later.ColumnSpan);
    }

    [Fact]
    public void UnsortedDenseSchedules_NeverProduceIntersectingCards()
    {
        var random = new Random(20261130);
        for (var sample = 0; sample < 100; sample++)
        {
            var intervals = Enumerable.Range(0, 40).Select(_ =>
            {
                var start = random.Next(0, 1400);
                return ((double)start, start + (double)random.Next(49, 240));
            }).ToList();
            var layout = TimelineLayout.Arrange(intervals);
            Assert.Equal(intervals.Count, layout.Select(item => item.Index).Distinct().Count());
            foreach (var a in layout)
            foreach (var b in layout.Where(b => b.Index > a.Index))
            {
                if (a.Start >= b.End || b.Start >= a.End)
                    continue;
                var aLeft = (double)a.Column / a.ColumnCount;
                var aRight = (double)(a.Column + a.ColumnSpan) / a.ColumnCount;
                var bLeft = (double)b.Column / b.ColumnCount;
                var bRight = (double)(b.Column + b.ColumnSpan) / b.ColumnCount;
                Assert.True(aRight <= bLeft || bRight <= aLeft, $"Cards {a.Index} and {b.Index} overlap");
            }
        }
    }

    [Fact]
    public void EmptyDay_HasNoCards() => Assert.Empty(TimelineLayout.Arrange([]));
}
