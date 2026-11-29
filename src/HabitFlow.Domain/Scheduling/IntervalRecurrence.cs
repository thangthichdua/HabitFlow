namespace HabitFlow.Domain;

/// <summary>Lặp mỗi N giờ/ngày/tuần/tháng/năm, tính từ mốc đầu (không cộng dồn, nên 31/01 + 1 tháng = 28/02, + 2 tháng = 31/03).</summary>
public sealed class IntervalRecurrence : RecurrenceRule
{
    public const string KindKey = "Interval";

    public RecurrenceInterval Interval { get; }

    public IntervalRecurrence(RecurrenceInterval interval) => Interval = interval;

    public override string Kind => KindKey;

    public override int MinimumGapMinutes => Interval.MinimumGapMinutes;

    public override string Describe() => Interval.Describe();

    public override RecurrenceSpec ToSpec() => new(KindKey, Interval.Value, Interval.Unit);

    protected override IEnumerable<DateTime> Generate(DateTime anchor, DateTime endExclusive)
    {
        for (var index = 0; ; index++)
        {
            var at = Interval.Step(anchor, index);
            if (at >= endExclusive)
                yield break;
            yield return at;
        }
    }
}
