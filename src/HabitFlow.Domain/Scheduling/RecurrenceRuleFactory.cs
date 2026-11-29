namespace HabitFlow.Domain;

/// <summary>Dạng phẳng của một luật lặp, khớp các cột PlanHabits + PlanHabitWeekdays.</summary>
public sealed record RecurrenceSpec(
    string Kind,
    decimal? IntervalValue = null,
    IntervalUnit? IntervalUnit = null,
    int? MonthDay = null,
    IReadOnlyCollection<DayOfWeek>? Weekdays = null);

/// <summary>Bảng đăng ký Kind → hàm dựng RecurrenceRule; kiểu lặp mới được đăng ký từ bên ngoài, không sửa lớp này.</summary>
public sealed class RecurrenceRuleFactory
{
    private readonly Dictionary<string, Func<RecurrenceSpec, RecurrenceRule>> _creators = new(StringComparer.Ordinal);

    public static RecurrenceRuleFactory CreateDefault() => new RecurrenceRuleFactory()
        .Register(IntervalRecurrence.KindKey, spec => new IntervalRecurrence(new RecurrenceInterval(
            spec.IntervalValue ?? throw Missing("IntervalValue", "Hãy nhập chu kỳ lặp."),
            spec.IntervalUnit ?? throw Missing("IntervalUnit", "Hãy chọn đơn vị chu kỳ."))))
        .Register(WeekdayRecurrence.KindKey, spec => new WeekdayRecurrence(spec.Weekdays ?? []))
        .Register(MonthlyDayRecurrence.KindKey, spec => new MonthlyDayRecurrence(
            spec.MonthDay ?? throw Missing("MonthDay", "Hãy chọn ngày trong tháng.")));

    public IReadOnlyCollection<string> Kinds => _creators.Keys;

    public RecurrenceRuleFactory Register(string kind, Func<RecurrenceSpec, RecurrenceRule> creator)
    {
        if (!_creators.TryAdd(kind, creator))
            throw new InvalidOperationException($"Kiểu lặp '{kind}' đã được đăng ký.");
        return this;
    }

    public RecurrenceRule Create(RecurrenceSpec spec) =>
        _creators.TryGetValue(spec.Kind, out var creator)
            ? creator(spec)
            : throw new ValidationException("RecurrenceKind", $"Kiểu lặp \"{spec.Kind}\" không được hỗ trợ.");

    private static ValidationException Missing(string field, string message) => new(field, message);
}
