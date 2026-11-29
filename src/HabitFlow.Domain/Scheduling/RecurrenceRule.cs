namespace HabitFlow.Domain;

/// <summary>
/// Strategy (GoF, nhóm hành vi): mỗi lớp con là một cách sinh lịch lặp; PlanHabit (Context) chỉ biết lớp cha.
/// Occurrences là Template Method: kiểm tra chung rồi giao phần sinh mốc cho lớp con.
/// Thêm kiểu lặp mới = thêm một lớp con + một dòng Register tại Composition Root, không sửa lớp cũ.
/// </summary>
public abstract class RecurrenceRule
{
    /// <summary>Khóa lưu vào cột PlanHabits.RecurrenceKind.</summary>
    public abstract string Kind { get; }

    /// <summary>Khoảng cách ngắn nhất giữa hai lượt liên tiếp, để kiểm tra thời lượng và giờ nhắc.</summary>
    public abstract int MinimumGapMinutes { get; }

    public abstract string Describe();

    /// <summary>Tham số để lưu xuống CSDL; RecurrenceRuleFactory dựng lại lớp con từ đây.</summary>
    public abstract RecurrenceSpec ToSpec();

    /// <summary>Các thời điểm bắt đầu lượt trong [startDate, endDate], mốc đầu là startDate + startTime.</summary>
    public IEnumerable<DateTime> Occurrences(DateOnly startDate, DateOnly endDate, TimeOnly startTime)
    {
        if (endDate < startDate)
            throw new ValidationException("EndDate", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        return Generate(startDate.ToDateTime(startTime), endDate.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    /// <summary>Sinh các mốc tăng dần, từ anchor (tính cả anchor nếu hợp lệ) đến trước endExclusive.</summary>
    protected abstract IEnumerable<DateTime> Generate(DateTime anchor, DateTime endExclusive);
}
