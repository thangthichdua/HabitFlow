using HabitFlow.Domain;

namespace HabitFlow.BLL;

/// <summary>EnteredValue là giá trị ghi trong chính nhật ký đang xem (một lượt có thể được ghi ở nhiều nhật ký).</summary>
public sealed record JournalRow(OccurrenceRecord Record, bool IsCatchUp, decimal? EnteredValue);

public sealed record JournalView(DateOnly Date, string? Note, bool Editable, IReadOnlyList<JournalRow> Rows, CompletionStats Stats);

public sealed record JournalEntryInput(int OccurrenceId, decimal ActualValue);

/// <summary>F4.1: nhật ký ngày. Chỉ nhật ký hôm nay được ghi; nó gồm lượt hôm nay và lượt chưa đạt của 2 ngày trước.</summary>
public sealed class JournalService(IUnitOfWorkFactory unitOfWork, IClock clock)
{
    private static readonly PlanStatus[] Recordable = [PlanStatus.Active, PlanStatus.Completed];

    public IReadOnlyList<JournalSummary> List(UserSession session)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        return work.Journals.ListSummaries(session.UserId);
    }

    public JournalView GetToday(UserSession session)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        using var work = unitOfWork.Begin();
        Overdue.Close(work, session, now);
        var journal = work.Journals.FindByDate(session.UserId, today);
        var entered = journal?.Entries.ToDictionary(e => e.OccurrenceId, e => e.ActualValue) ?? [];
        var rows = work.Occurrences
            .Search(session.UserId, new OccurrenceFilter(today.AddDays(-HabitOccurrence.CatchUpDays), today, PlanStatuses: Recordable))
            .Where(r => r.Occurrence.DueDate == today
                        || r.Occurrence.Status == OccurrenceStatus.Pending
                        || entered.ContainsKey(r.Occurrence.Id))
            .Select(r => new JournalRow(r, r.Occurrence.DueDate < today, entered.GetValueOrDefault(r.Occurrence.Id)))
            .ToList();
        work.Commit();
        return new JournalView(today, journal?.Note, true, rows, CompletionStats.Of(rows.Select(r => r.Record.Occurrence), now));
    }

    /// <summary>Xem lại nhật ký một ngày trước (chỉ đọc); kết quả hiển thị là giá trị đã ghi trong nhật ký ngày đó.</summary>
    public JournalView GetJournal(UserSession session, DateOnly date)
    {
        Access.RequireMember(session);
        if (date == DateOnly.FromDateTime(clock.Now))
            return GetToday(session);
        using var work = unitOfWork.Begin();
        var journal = work.Journals.FindByDate(session.UserId, date);
        if (journal is null)
            return new JournalView(date, null, false, [], new CompletionStats(0, 0, 0));
        var entered = journal.Entries.ToDictionary(e => e.OccurrenceId, e => e.ActualValue);
        var rows = work.Occurrences.FindByIds(session.UserId, entered.Keys.ToList())
            .Select(r => new JournalRow(r, r.Occurrence.DueDate < date, entered[r.Occurrence.Id]))
            .ToList();
        var done = rows.Count(r => r.EnteredValue >= r.Record.Occurrence.TargetSnapshot);
        return new JournalView(date, journal.Note, false, rows, new CompletionStats(rows.Count, done, 0));
    }

    /// <summary>
    /// UC05 – giao dịch phức hợp: DailyJournals + JournalEntries + trạng thái/điểm thưởng của HabitOccurrences
    /// trong một transaction; lỗi ở bất kỳ dòng nào thì không dòng nào được lưu.
    /// </summary>
    public void SaveToday(UserSession session, string? note, IReadOnlyList<JournalEntryInput> entries) =>
        Save(session, entries, journal => journal.EditNote(note, clock.Now));

    /// <summary>Ghi nhanh một lượt (một lần nhấn trên giao diện); ghi chú của nhật ký giữ nguyên.</summary>
    public void Record(UserSession session, int occurrenceId, decimal actualValue) =>
        Save(session, [new JournalEntryInput(occurrenceId, actualValue)], _ => { });

    /// <summary>Chỉ cập nhật ghi chú của nhật ký hôm nay.</summary>
    public void SaveNote(UserSession session, string? note) =>
        Save(session, [], journal => journal.EditNote(note, clock.Now));

    private void Save(UserSession session, IReadOnlyList<JournalEntryInput> entries, Action<DailyJournal> editNote)
    {
        Access.RequireMember(session);
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        using var work = unitOfWork.Begin();
        var ids = entries.Select(e => e.OccurrenceId).Distinct().ToList();
        var records = work.Occurrences.FindByIds(session.UserId, ids).ToDictionary(r => r.Occurrence.Id);
        if (records.Count != ids.Count)
            throw new AuthorizationException("Có lượt thực hiện không tồn tại hoặc không thuộc tài khoản của bạn.");
        foreach (var planId in records.Values.Select(r => r.PlanId).Distinct())
            Access.Owned(work.Plans.FindById(planId), p => p.UserId, session, "kế hoạch").EnsureAcceptsResults();

        var journal = work.Journals.FindByDate(session.UserId, today) ?? new DailyJournal(session.UserId, today);
        editNote(journal);
        foreach (var entry in entries)
        {
            var occurrence = records[entry.OccurrenceId].Occurrence;
            if (occurrence.ActualValue == entry.ActualValue)
                continue;
            journal.Record(occurrence, entry.ActualValue, now);
            work.Occurrences.Update(occurrence);
        }
        work.Journals.Save(journal);
        work.Commit();
    }
}

/// <summary>Chốt Bỏ lỡ cho các lượt quá hạn ghi bù; quy tắc nằm ở HabitOccurrence.CloseIfOverdue.</summary>
internal static class Overdue
{
    public static void Close(IUnitOfWork work, UserSession session, DateTime now)
    {
        var lastExpiredDay = DateOnly.FromDateTime(now).AddDays(-HabitOccurrence.CatchUpDays - 1);
        foreach (var record in work.Occurrences.Search(session.UserId, new OccurrenceFilter(To: lastExpiredDay, Status: OccurrenceStatus.Pending)))
            if (record.Occurrence.CloseIfOverdue(now))
                work.Occurrences.Update(record.Occurrence);
    }
}
