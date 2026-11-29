namespace HabitFlow.Domain;

/// <summary>Lặp vào các thứ được chọn trong tuần, cùng một giờ bắt đầu.</summary>
public sealed class WeekdayRecurrence : RecurrenceRule
{
    public const string KindKey = "Weekdays";

    private readonly SortedSet<DayOfWeek> _days;

    public WeekdayRecurrence(IEnumerable<DayOfWeek> days)
    {
        _days = new SortedSet<DayOfWeek>(days);
        if (_days.Count == 0)
            throw new ValidationException("Weekdays", "Hãy chọn ít nhất một thứ trong tuần.");
    }

    public IReadOnlyCollection<DayOfWeek> Days => _days;

    public override string Kind => KindKey;

    public override int MinimumGapMinutes
    {
        get
        {
            var days = _days.Select(d => (int)d).ToList();
            var gap = 7 - days[^1] + days[0];  // khoảng vòng qua cuối tuần
            for (var i = 1; i < days.Count; i++)
                gap = Math.Min(gap, days[i] - days[i - 1]);
            return gap * 1440;
        }
    }

    public override string Describe() =>
        string.Join(", ", _days.OrderBy(d => ((int)d + 6) % 7).Select(d => d.ToVietnameseShort()));

    public override RecurrenceSpec ToSpec() => new(KindKey, Weekdays: _days.ToArray());

    protected override IEnumerable<DateTime> Generate(DateTime anchor, DateTime endExclusive)
    {
        for (var at = anchor; at < endExclusive; at = at.AddDays(1))
            if (_days.Contains(at.DayOfWeek))
                yield return at;
    }
}
