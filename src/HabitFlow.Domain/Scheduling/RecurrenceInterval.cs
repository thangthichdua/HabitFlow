namespace HabitFlow.Domain;

/// <summary>
/// Chu kỳ lặp do người dùng nhập (số thập phân + đơn vị), quy về bước nguyên:
/// giờ/ngày/tuần thành phút, tháng/năm thành tháng (1,5 năm = 18 tháng). Tháng không có độ dài cố định
/// nên không quy tháng ra phút.
/// </summary>
public sealed record RecurrenceInterval
{
    public decimal Value { get; }
    public IntervalUnit Unit { get; }
    public int? StepMinutes { get; }
    public int? StepMonths { get; }

    public RecurrenceInterval(decimal value, IntervalUnit unit)
    {
        if (value <= 0)
            throw new ValidationException(nameof(Value), "Chu kỳ lặp phải lớn hơn 0.");
        Value = value;
        Unit = unit;
        switch (unit)
        {
            case IntervalUnit.Hour:
            case IntervalUnit.Day:
            case IntervalUnit.Week:
                StepMinutes = Whole(value * MinutesPer(unit),
                    "Chu kỳ phải quy được ra số phút nguyên (ví dụ 1,5 giờ = 90 phút).");
                break;
            case IntervalUnit.Month:
                StepMonths = Whole(value, "Chu kỳ theo tháng phải là số nguyên; chu kỳ lẻ hãy dùng đơn vị ngày.");
                break;
            case IntervalUnit.Year:
                StepMonths = Whole(value * 12, "Chu kỳ theo năm phải quy được ra số tháng nguyên (ví dụ 1,5 năm = 18 tháng).");
                break;
            default:
                throw new ValidationException(nameof(Unit), "Đơn vị chu kỳ không hợp lệ.");
        }
    }

    public DateTime Step(DateTime anchor, int index) =>
        StepMinutes is int minutes ? anchor.AddMinutes((long)minutes * index) : anchor.AddMonths(StepMonths!.Value * index);

    /// <summary>Khoảng cách ngắn nhất giữa hai lượt; tháng ngắn nhất có 28 ngày.</summary>
    public int MinimumGapMinutes => StepMinutes ?? (int)Math.Min(int.MaxValue, StepMonths!.Value * 28L * 1440);

    public string Describe() => $"Mỗi {Value.ToString("0.##", Text.Vietnamese)} {Unit.ToVietnamese()}";

    private static int MinutesPer(IntervalUnit unit) => unit switch
    {
        IntervalUnit.Hour => 60,
        IntervalUnit.Day => 1440,
        _ => 10080
    };

    private static int Whole(decimal amount, string message)
    {
        if (amount != decimal.Truncate(amount) || amount < 1 || amount > int.MaxValue)
            throw new ValidationException(nameof(Value), message);
        return (int)amount;
    }
}
