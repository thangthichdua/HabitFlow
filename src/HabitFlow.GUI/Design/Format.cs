using HabitFlow.Domain;

namespace HabitFlow.GUI.Design;

/// <summary>Định dạng hiển thị tiếng Việt: thứ, ngày dài, số, khoảng thời gian tương đối, lời chào.</summary>
public static class Format
{
    public static string Weekday(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ Nhật",
    };

    /// <summary>"Thứ Hai, 30 tháng 11, 2026".</summary>
    public static string LongDate(DateOnly day) => $"{Weekday(day.DayOfWeek)}, {day.Day} tháng {day.Month}, {day.Year}";

    public static string Date(DateOnly day) => day.ToString("dd/MM/yyyy");

    public static string Short(DateOnly day) => day.ToString("dd/MM");

    public static string Number(decimal value) => value.ToString("0.##", Text.Vietnamese);

    public static string Percent(decimal? value) => value is { } v ? $"{v.ToString("0.#", Text.Vietnamese)}%" : "—";

    public static string Greeting(DateTime now) => now.Hour switch
    {
        < 11 => "Chào buổi sáng",
        < 14 => "Chào buổi trưa",
        < 18 => "Chào buổi chiều",
        _ => "Chào buổi tối",
    };

    /// <summary>"còn 31 ngày", "hết hạn hôm nay", "quá hạn 3 ngày", "bắt đầu sau 5 ngày".</summary>
    public static string Deadline(DateOnly start, DateOnly end, DateOnly today)
    {
        if (today < start)
            return $"bắt đầu sau {start.DayNumber - today.DayNumber} ngày";
        var left = end.DayNumber - today.DayNumber;
        return left switch
        {
            > 0 => $"còn {left} ngày",
            0 => "hết hạn hôm nay",
            _ => $"đã kết thúc {-left} ngày trước",
        };
    }

    public static string Minutes(int minutes) => minutes % 60 == 0 && minutes >= 60 ? $"{minutes / 60} giờ" : $"{minutes} phút";
}
