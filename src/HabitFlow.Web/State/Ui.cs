using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Design;

namespace HabitFlow.Web;

/// <summary>Hằng số và định dạng nhỏ cho giao diện web (bảng màu giống Design/Theme.cs của WinForms).</summary>
public static class Ui
{
    public static readonly string[] CategoryColors =
        ["#2FA66A", "#3B82F6", "#8B5CF6", "#F59E0B", "#EF4444", "#EC4899", "#14B8A6", "#6366F1", "#84CC16", "#64748B"];

    public static readonly (string Key, string Name, string Color)[] Accents =
        [("indigo", "Chàm", "#5B5BEB"), ("blue", "Xanh dương", "#2F7BEB"), ("violet", "Tím", "#7C5CFA"), ("teal", "Xanh ngọc", "#0E9F8E")];

    public static string Emoji(string? key) => HabitIcons.Emoji(key);

    /// <summary>Màu danh mục an toàn để đặt vào style (chỉ nhận #RRGGBB, còn lại dùng màu nhấn).</summary>
    public static string Color(string? html) =>
        html is { Length: 7 } && html[0] == '#' && html.Skip(1).All(Uri.IsHexDigit) ? html : "var(--primary)";

    public static string Bubble(string? html) => $"background:color-mix(in srgb,{Color(html)} 15%,var(--surface));color:{Color(html)}";

    public static string StatusClass(OccurrenceStatus status) => status switch
    {
        OccurrenceStatus.Done => "done",
        OccurrenceStatus.Missed => "missed",
        _ => "",
    };

    public static string PillClass(OccurrenceStatus status) => status switch
    {
        OccurrenceStatus.Done => "success",
        OccurrenceStatus.Missed => "danger",
        _ => "",
    };

    public static string PlanPill(PlanStatus status) => status switch
    {
        PlanStatus.Active => "primary",
        PlanStatus.Completed => "success",
        PlanStatus.Cancelled => "danger",
        _ => "",
    };

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "?" : parts.Length == 1 ? parts[0][..1].ToUpperInvariant() : $"{parts[^2][0]}{parts[^1][0]}".ToUpperInvariant();
    }

    public static string GivenName(string fullName) => fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? fullName;

    public static string Progress(OccurrenceRecord r) =>
        $"{Format.Number(r.Occurrence.ActualValue ?? 0)}/{Format.Number(r.Occurrence.TargetSnapshot)} {r.Unit}";

    public static DateOnly WeekStart(DateOnly day) => ReportService.PeriodStart(day, ReportPeriod.Week);

    public static CompletionStats Sum(IEnumerable<PeriodRow> rows) =>
        new(rows.Sum(r => r.Stats.Due), rows.Sum(r => r.Stats.Done), rows.Sum(r => r.Stats.BonusPoints));

    public static string Pct(decimal? rate) => rate is { } r ? r.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "0";

    /// <summary>Lượt còn ghi được: mục tiêu nhận kết quả, đã tới ngày, còn trong hạn ghi bù (BR04).</summary>
    public static bool Recordable(OccurrenceRecord record, DateOnly today) =>
        record.PlanStatus is PlanStatus.Active or PlanStatus.Completed
        && record.Occurrence.DueDate <= today
        && record.Occurrence.DueDate >= today.AddDays(-HabitOccurrence.CatchUpDays)
        && record.Occurrence.Status != OccurrenceStatus.Missed;
}

/// <summary>Một việc trong danh sách hôm nay / chi tiết ngày.</summary>
public sealed record TodayItem(OccurrenceRecord Record, string Icon, int Streak, bool IsCatchUp);
