namespace HabitFlow.Domain;

public readonly record struct StreakResult(int Current, int Longest);

/// <summary>
/// BR05: streak tính theo các lượt có lịch, nên ngày không có lịch không làm đứt chuỗi.
/// Lượt Done cộng chuỗi, lượt Missed (kể cả quá hạn ghi bù) cắt chuỗi; lượt còn mở hoặc tương lai bỏ qua.
/// </summary>
public static class StreakCalculator
{
    public static StreakResult Calculate(IEnumerable<HabitOccurrence> occurrences, DateTime now)
    {
        int current = 0, longest = 0;
        foreach (var occurrence in occurrences.OrderBy(o => o.DueAt))
        {
            switch (occurrence.OutcomeAt(now))
            {
                case OccurrenceOutcome.Done:
                    current++;
                    longest = Math.Max(longest, current);
                    break;
                case OccurrenceOutcome.Missed:
                    current = 0;
                    break;
            }
        }
        return new StreakResult(current, longest);
    }
}

/// <summary>
/// BR06: mẫu số là các lượt đã đến hạn tại thời điểm xem, cộng các lượt chưa đến giờ nhưng đã hoàn thành sớm;
/// không có lượt nào thì Rate = null ("Chưa có dữ liệu").
/// </summary>
public sealed record CompletionStats(int Due, int Done, int BonusPoints)
{
    public decimal? Rate => Due == 0 ? null : Math.Round(100m * Done / Due, 1, MidpointRounding.AwayFromZero);

    public string RateText => Rate is decimal rate ? $"{rate.ToString("0.#", Text.Vietnamese)}%" : "Chưa có dữ liệu";

    public static CompletionStats Of(IEnumerable<HabitOccurrence> occurrences, DateTime now)
    {
        var counted = occurrences.Where(o => o.DueAt <= now || o.Status == OccurrenceStatus.Done).ToList();
        return new CompletionStats(
            counted.Count,
            counted.Count(o => o.Status == OccurrenceStatus.Done),
            counted.Sum(o => o.BonusPoints));
    }
}
