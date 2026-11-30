using System.Globalization;
using HabitFlow.Domain;

namespace HabitFlow.BLL;

public enum ReportPeriod { Week, Month }

public sealed record ReportFilter(DateOnly From, DateOnly To, int? CategoryId = null, int? PlanId = null, int? HabitId = null);

/// <summary>Scheduled = mọi lượt có lịch trong kỳ (kể cả chưa đến giờ) – dùng cho tiến độ trong ngày; Stats theo BR06.</summary>
public sealed record PeriodRow(string Label, DateOnly Start, CompletionStats Stats, int Scheduled = 0);

public sealed record RetentionRow(int HabitId, string HabitName, string CategoryName, StreakResult Streak, CompletionStats Stats);

public sealed record IncompleteRow(OccurrenceRecord Record, decimal Missing);

public sealed record CategoryProgress(int CategoryId, string CategoryName, string Color, CompletionStats Stats);

public sealed record TodayDashboard(DateOnly Date, CompletionStats Overall, IReadOnlyList<CategoryProgress> ByCategory,
    IReadOnlyList<OccurrenceRecord> Upcoming);

public sealed record OccurrenceSearchResult(IReadOnlyList<OccurrenceRecord> Rows, CompletionStats Stats);

/// <summary>Tiến độ một mục tiêu: Done / Total là phần đã làm trên toàn bộ lượt dự kiến; Stats là tỷ lệ trên các lượt đã đến hạn.</summary>
public sealed record GoalProgress(Plan Plan, int Total, CompletionStats Stats)
{
    public decimal Percent => Total == 0 ? 0 : Math.Round(100m * Stats.Done / Total, 1, MidpointRounding.AwayFromZero);
}

/// <summary>Lịch của một thói quen trong một mục tiêu, đã diễn giải thành chữ.</summary>
public sealed record HabitSchedule(int PlanId, string PlanName, PlanStatus PlanStatus, string Frequency, TimeOnly StartTime,
    int DurationMinutes, int? ReminderMinutesBefore, decimal Target);

/// <summary>Mọi thứ một thẻ thói quen cần: lịch, lượt hôm nay, tiến độ tuần này, chuỗi ngày.</summary>
public sealed record HabitBoardItem(Habit Habit, HabitCategory Category, IReadOnlyList<HabitSchedule> Schedules,
    IReadOnlyList<OccurrenceRecord> Today, CompletionStats Week, StreakResult Streak, CompletionStats AllTime);

/// <summary>
/// F4.2, F4.4, F5: tra cứu, lịch biểu và ba báo cáo. Mỗi báo cáo đọc một lần bằng truy vấn JOIN rồi tổng hợp
/// bằng chính các lớp Domain (CompletionStats, StreakCalculator) nên số liệu khớp với quy tắc BR05/BR06.
/// </summary>
public sealed class ReportService(IUnitOfWorkFactory unitOfWork, IClock clock)
{
    public OccurrenceSearchResult Search(UserSession session, OccurrenceFilter filter)
    {
        if (filter.From is { } from && filter.To is { } to && to < from)
            throw new ValidationException("To", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        var now = clock.Now;
        var rows = Read(session, filter, now);
        return new OccurrenceSearchResult(rows, CompletionStats.Of(rows.Select(r => r.Occurrence), now));
    }

    public TodayDashboard Today(UserSession session)
    {
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        var rows = Read(session, new OccurrenceFilter(today, today), now);
        var byCategory = rows
            .GroupBy(r => (r.CategoryId, r.CategoryName, r.CategoryColor))
            .Select(g => new CategoryProgress(g.Key.CategoryId, g.Key.CategoryName, g.Key.CategoryColor,
                CompletionStats.Of(g.Select(r => r.Occurrence), now)))
            .OrderBy(c => c.CategoryName, StringComparer.Create(Text.Vietnamese, true))
            .ToList();
        var upcoming = rows.Where(r => r.Occurrence.Status == OccurrenceStatus.Pending && r.Occurrence.DueAt > now).Take(5).ToList();
        return new TodayDashboard(today, CompletionStats.Of(rows.Select(r => r.Occurrence), now), byCategory, upcoming);
    }

    /// <summary>Tỷ lệ theo từng ngày trong khoảng (kể cả ngày không có lịch, Due = 0) – cho biểu đồ tuần và xu hướng.</summary>
    public IReadOnlyList<PeriodRow> Daily(UserSession session, DateOnly from, DateOnly to, int? categoryId = null, int? planId = null)
    {
        var now = clock.Now;
        var byDay = Read(session, ToFilter(new ReportFilter(from, to, categoryId, planId)), now).ToLookup(r => r.Occurrence.DueDate);
        var rows = new List<PeriodRow>();
        for (var day = from; day <= to; day = day.AddDays(1))
            rows.Add(new PeriodRow(day.ToString("dd/MM"), day, CompletionStats.Of(byDay[day].Select(r => r.Occurrence), now), byDay[day].Count()));
        return rows;
    }

    /// <summary>Tiến độ mọi mục tiêu (kế hoạch) của người dùng, kể cả lượt tương lai.</summary>
    public IReadOnlyList<GoalProgress> Goals(UserSession session)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        using var work = unitOfWork.Begin();
        Overdue.Close(work, session, now);
        var byPlan = work.Occurrences.Search(session.UserId, new OccurrenceFilter()).ToLookup(r => r.PlanId);
        var goals = work.Plans.ListByUser(session.UserId)
            .Select(p => new GoalProgress(p, byPlan[p.Id].Count(), CompletionStats.Of(byPlan[p.Id].Select(r => r.Occurrence), now)))
            .ToList();
        work.Commit();
        return goals;
    }

    /// <summary>Bảng thói quen: mỗi thói quen kèm lịch trong các mục tiêu Nháp/Đang chạy, lượt hôm nay, tuần này và streak.</summary>
    public IReadOnlyList<HabitBoardItem> Board(UserSession session)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        var weekStart = PeriodStart(today, ReportPeriod.Week);
        using var work = unitOfWork.Begin();
        Overdue.Close(work, session, now);
        var categories = work.Categories.ListByUser(session.UserId).ToDictionary(c => c.Category.Id, c => c.Category);
        var plans = work.Plans.ListByUser(session.UserId).Where(p => p.Status is PlanStatus.Draft or PlanStatus.Active).ToList();
        var byHabit = work.Occurrences.Search(session.UserId, new OccurrenceFilter()).ToLookup(r => r.HabitId);
        var board = work.Habits.ListByUser(session.UserId)
            .Select(h =>
            {
                var occurrences = byHabit[h.Id].ToList();
                var schedules = plans
                    .SelectMany(p => p.Habits.Where(ph => ph.HabitId == h.Id).Select(ph => new HabitSchedule(p.Id, p.Name, p.Status,
                        Frequency(ph.Rule), ph.StartTime, ph.DurationMinutes, ph.ReminderMinutesBefore, ph.TargetValue)))
                    .OrderBy(s => s.PlanStatus == PlanStatus.Active ? 0 : 1)
                    .ToList();
                return new HabitBoardItem(h, categories[h.CategoryId], schedules,
                    occurrences.Where(r => r.Occurrence.DueDate == today).OrderBy(r => r.Occurrence.DueAt).ToList(),
                    CompletionStats.Of(occurrences.Where(r => r.Occurrence.DueDate >= weekStart && r.Occurrence.DueDate < weekStart.AddDays(7))
                        .Select(r => r.Occurrence), now),
                    StreakCalculator.Calculate(occurrences.Select(r => r.Occurrence), now),
                    CompletionStats.Of(occurrences.Select(r => r.Occurrence), now));
            })
            .OrderBy(i => i.Category.SortOrder).ThenBy(i => i.Habit.Name, StringComparer.Create(Text.Vietnamese, true))
            .ToList();
        work.Commit();
        return board;
    }

    /// <summary>Diễn giải luật lặp cho người dùng: "Hằng ngày" thay cho "Mỗi 1 ngày" hoặc đủ 7 thứ.</summary>
    public static string Frequency(RecurrenceRule rule) => rule.ToSpec() switch
    {
        { Kind: IntervalRecurrence.KindKey, IntervalValue: 1, IntervalUnit: IntervalUnit.Day } => "Hằng ngày",
        { Kind: WeekdayRecurrence.KindKey, Weekdays.Count: 7 } => "Hằng ngày",
        { Kind: IntervalRecurrence.KindKey, IntervalValue: 1, IntervalUnit: IntervalUnit.Week } => "Hằng tuần",
        _ => rule.Describe(),
    };

    /// <summary>R1 – kế hoạch và thực hiện theo tuần (ISO, bắt đầu Thứ Hai) hoặc theo tháng.</summary>
    public IReadOnlyList<PeriodRow> PlanVsActual(UserSession session, ReportFilter filter, ReportPeriod period)
    {
        var now = clock.Now;
        return Read(session, ToFilter(filter), now)
            .GroupBy(r => PeriodStart(r.Occurrence.DueDate, period))
            .OrderBy(g => g.Key)
            .Select(g => new PeriodRow(PeriodLabel(g.Key, period), g.Key, CompletionStats.Of(g.Select(r => r.Occurrence), now)))
            .ToList();
    }

    /// <summary>R2 – mức duy trì từng thói quen trong kỳ: streak hiện tại, dài nhất, tỷ lệ.</summary>
    public IReadOnlyList<RetentionRow> Retention(UserSession session, ReportFilter filter)
    {
        var now = clock.Now;
        return Read(session, ToFilter(filter), now)
            .GroupBy(r => (r.HabitId, r.HabitName, r.CategoryName))
            .Select(g => new RetentionRow(g.Key.HabitId, g.Key.HabitName, g.Key.CategoryName,
                StreakCalculator.Calculate(g.Select(r => r.Occurrence), now),
                CompletionStats.Of(g.Select(r => r.Occurrence), now)))
            .OrderBy(r => r.HabitName, StringComparer.Create(Text.Vietnamese, true))
            .ToList();
    }

    /// <summary>R3 – các lượt đã đến hạn mà chưa đạt, kèm lượng còn thiếu so với mục tiêu lúc sinh lượt.</summary>
    public IReadOnlyList<IncompleteRow> Incomplete(UserSession session, ReportFilter filter)
    {
        var now = clock.Now;
        return Read(session, ToFilter(filter), now)
            .Where(r => r.Occurrence.DueAt <= now && r.Occurrence.Status != OccurrenceStatus.Done)
            .Select(r => new IncompleteRow(r, Math.Max(0, r.Occurrence.TargetSnapshot - (r.Occurrence.ActualValue ?? 0))))
            .ToList();
    }

    public static DateOnly PeriodStart(DateOnly day, ReportPeriod period) => period == ReportPeriod.Month
        ? new DateOnly(day.Year, day.Month, 1)
        : day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static string PeriodLabel(DateOnly start, ReportPeriod period)
    {
        if (period == ReportPeriod.Month)
            return $"Tháng {start.Month}/{start.Year}";
        var monday = start.ToDateTime(TimeOnly.MinValue);
        return $"W{ISOWeek.GetWeekOfYear(monday)}-{ISOWeek.GetYear(monday)} ({start:dd/MM}–{start.AddDays(6):dd/MM})";
    }

    private static OccurrenceFilter ToFilter(ReportFilter filter)
    {
        if (filter.To < filter.From)
            throw new ValidationException("To", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        return new OccurrenceFilter(filter.From, filter.To, filter.CategoryId, filter.HabitId, filter.PlanId);
    }

    private IReadOnlyList<OccurrenceRecord> Read(UserSession session, OccurrenceFilter filter, DateTime now)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        Overdue.Close(work, session, now);
        var rows = work.Occurrences.Search(session.UserId, filter);
        work.Commit();
        return rows;
    }
}

public sealed record Reminder(string HabitName, DateTime DueAt, int MinutesLeft);

/// <summary>F4.3 – BR11: lấy các lượt cần nhắc và đánh dấu đã nhắc để không nhắc lại.</summary>
public sealed class ReminderService(IUnitOfWorkFactory unitOfWork, IClock clock)
{
    private static readonly PlanStatus[] ActiveOnly = [PlanStatus.Active];

    public IReadOnlyList<Reminder> CollectDue(UserSession session)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        using var work = unitOfWork.Begin();
        var due = work.Occurrences
            .Search(session.UserId, new OccurrenceFilter(today, today.AddDays(1), Status: OccurrenceStatus.Pending, PlanStatuses: ActiveOnly))
            .Where(r => r.Occurrence.ShouldRemind(now, r.ReminderMinutesBefore))
            .ToList();
        foreach (var record in due)
        {
            record.Occurrence.MarkReminded(now);
            work.Occurrences.Update(record.Occurrence);
        }
        work.Commit();
        return due.Select(r => new Reminder(r.HabitName, r.Occurrence.DueAt, (int)Math.Ceiling((r.Occurrence.DueAt - now).TotalMinutes))).ToList();
    }
}
