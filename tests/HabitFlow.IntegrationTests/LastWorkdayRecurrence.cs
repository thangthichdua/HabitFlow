using HabitFlow.Domain;

namespace HabitFlow.IntegrationTests;

/// <summary>Kiểu lặp thứ tư, viết ngoài src để chứng minh OCP: ngày làm việc (T2–T6) cuối cùng của mỗi tháng.</summary>
public sealed class LastWorkdayRecurrence : RecurrenceRule
{
    public const string KindKey = "LastWorkday";

    public override string Kind => KindKey;

    // Gần nhau nhất là 28 ngày, ví dụ 31/01/2001 → 28/02/2001.
    public override int MinimumGapMinutes => 28 * 1440;

    public override string Describe() => "Ngày làm việc cuối tháng";

    public override RecurrenceSpec ToSpec() => new(KindKey);

    protected override IEnumerable<DateTime> Generate(DateTime anchor, DateTime endExclusive)
    {
        for (var month = new DateTime(anchor.Year, anchor.Month, 1); month < endExclusive; month = month.AddMonths(1))
        {
            var day = month.AddMonths(1).AddDays(-1);
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                day = day.AddDays(-1);
            var at = day + anchor.TimeOfDay;
            if (at >= anchor && at < endExclusive)
                yield return at;
        }
    }
}
