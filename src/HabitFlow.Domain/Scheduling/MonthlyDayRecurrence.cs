namespace HabitFlow.Domain;

/// <summary>Lặp vào một ngày cố định hằng tháng; tháng không có ngày đó thì lấy ngày cuối tháng (31 → 28/02).</summary>
public sealed class MonthlyDayRecurrence : RecurrenceRule
{
    public const string KindKey = "MonthlyDay";

    public int Day { get; }

    public MonthlyDayRecurrence(int day)
    {
        if (day is < 1 or > 31)
            throw new ValidationException(nameof(Day), "Ngày trong tháng phải từ 1 đến 31.");
        Day = day;
    }

    public override string Kind => KindKey;

    public override int MinimumGapMinutes => 28 * 1440;

    public override string Describe() => $"Ngày {Day} hằng tháng";

    public override RecurrenceSpec ToSpec() => new(KindKey, MonthDay: Day);

    protected override IEnumerable<DateTime> Generate(DateTime anchor, DateTime endExclusive)
    {
        var month = new DateTime(anchor.Year, anchor.Month, 1);
        while (true)
        {
            var day = Math.Min(Day, DateTime.DaysInMonth(month.Year, month.Month));
            var at = month.AddDays(day - 1) + anchor.TimeOfDay;
            if (at >= endExclusive)
                yield break;
            if (at >= anchor)
                yield return at;
            month = month.AddMonths(1);
        }
    }
}
