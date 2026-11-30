using System.Globalization;
using System.Text;

namespace HabitFlow.Domain;

/// <summary>Chuẩn hóa văn bản người dùng nhập và tiếng Việt hiển thị.</summary>
public static class Text
{
    public static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>Bỏ khoảng trắng thừa và đưa về dạng Unicode dựng sẵn (NFC): bộ gõ có thể sinh "ọ" dạng tổ hợp.</summary>
    public static string Normalize(string? value) =>
        string.Join(' ', (value ?? string.Empty).Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>So trùng tên không phân biệt hoa/thường, đúng cả với chữ có dấu (SQLite NOCASE chỉ đúng với ASCII).</summary>
    public static bool SameName(string? a, string? b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    internal static string Required(string? value, string field, string label, int maxLength)
    {
        var text = Normalize(value);
        if (text.Length == 0)
            throw new ValidationException(field, $"{label} không được để trống.");
        if (text.Length > maxLength)
            throw new ValidationException(field, $"{label} tối đa {maxLength} ký tự.");
        return text;
    }

    internal static string? Optional(string? value, string field, string label, int maxLength)
    {
        var text = Normalize(value);
        if (text.Length > maxLength)
            throw new ValidationException(field, $"{label} tối đa {maxLength} ký tự.");
        return text.Length == 0 ? null : text;
    }

    public static string ToVietnamese(this PlanStatus status) => status switch
    {
        PlanStatus.Draft => "Nháp",
        PlanStatus.Active => "Đang chạy",
        PlanStatus.Completed => "Hoàn tất",
        PlanStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };

    public static string ToVietnamese(this PlanPriority priority) => priority switch
    {
        PlanPriority.High => "Cao",
        PlanPriority.Low => "Thấp",
        _ => "Trung bình",
    };

    public static string ToVietnamese(this OccurrenceStatus status) => status switch
    {
        OccurrenceStatus.Pending => "Chờ",
        OccurrenceStatus.Done => "Hoàn thành",
        OccurrenceStatus.Missed => "Bỏ lỡ",
        _ => status.ToString()
    };

    public static string ToVietnamese(this IntervalUnit unit) => unit switch
    {
        IntervalUnit.Hour => "giờ",
        IntervalUnit.Day => "ngày",
        IntervalUnit.Week => "tuần",
        IntervalUnit.Month => "tháng",
        IntervalUnit.Year => "năm",
        _ => unit.ToString()
    };

    public static string ToVietnameseShort(this DayOfWeek day) => day == DayOfWeek.Sunday ? "CN" : $"T{(int)day + 1}";
}
