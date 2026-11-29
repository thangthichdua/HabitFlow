using System.Text;
using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.DAL;

internal sealed class OccurrenceRepository(DbSession db) : IOccurrenceRepository
{
    /// <summary>Một truy vấn JOIN cho cả danh sách; kết quả thực tế là dòng nhật ký ghi muộn nhất của lượt.</summary>
    private const string Select =
        """
        SELECT o.OccurrenceId, o.PlanHabitId, o.DueAt, o.TargetSnapshot, o.Status, o.CompletedAt, o.BonusPoints, o.ReminderSentAt,
               (SELECT je.ActualValue FROM JournalEntries je WHERE je.OccurrenceId = o.OccurrenceId
                ORDER BY je.RecordedAt DESC LIMIT 1) AS ActualValue,
               p.PlanId, p.Name AS PlanName, p.Status AS PlanStatus, h.HabitId, h.Name AS HabitName, h.Unit,
               c.CategoryId, c.Name AS CategoryName, c.Color AS CategoryColor, ph.DurationMinutes, ph.ReminderMinutesBefore
        FROM HabitOccurrences o
        JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId
        JOIN Plans p ON p.PlanId = ph.PlanId
        JOIN Habits h ON h.HabitId = ph.HabitId
        JOIN HabitCategories c ON c.CategoryId = h.CategoryId
        WHERE p.UserId = @UserId
        """;

    public IReadOnlyList<OccurrenceRecord> Search(int userId, OccurrenceFilter f)
    {
        var sql = new StringBuilder(Select);
        if (f.From is not null) sql.Append(" AND o.DueAt >= @From");
        if (f.To is not null) sql.Append(" AND o.DueAt < @ToExclusive");
        if (f.CategoryId is not null) sql.Append(" AND c.CategoryId = @CategoryId");
        if (f.HabitId is not null) sql.Append(" AND h.HabitId = @HabitId");
        if (f.PlanId is not null) sql.Append(" AND p.PlanId = @PlanId");
        if (f.Status is not null) sql.Append(" AND o.Status = @Status");
        if (f.PlanStatuses is not null) sql.Append(" AND p.Status IN @PlanStatuses");
        if (f.ExcludePlanId is not null) sql.Append(" AND p.PlanId <> @ExcludePlanId");
        sql.Append(" ORDER BY o.DueAt, o.OccurrenceId");
        return db.Query<Row>(sql.ToString(), new
        {
            UserId = userId,
            From = f.From is { } from ? Sql.Text(from) : null,
            ToExclusive = f.To is { } to ? Sql.Text(to.AddDays(1)) : null,
            f.CategoryId,
            f.HabitId,
            f.PlanId,
            Status = f.Status?.ToString(),
            PlanStatuses = f.PlanStatuses?.Select(s => s.ToString()).ToList(),
            f.ExcludePlanId
        }).Select(Map).ToList();
    }

    public IReadOnlyList<OccurrenceRecord> FindByIds(int userId, IReadOnlyCollection<int> occurrenceIds) =>
        occurrenceIds.Count == 0
            ? []
            : db.Query<Row>($"{Select} AND o.OccurrenceId IN @Ids ORDER BY o.DueAt", new { UserId = userId, Ids = occurrenceIds })
                .Select(Map).ToList();

    public void AddRange(IEnumerable<HabitOccurrence> occurrences)
    {
        foreach (var o in occurrences)
            o.Id = db.Insert(
                """
                INSERT INTO HabitOccurrences (PlanHabitId, DueAt, TargetSnapshot, Status, CompletedAt, BonusPoints, ReminderSentAt)
                VALUES (@PlanHabitId, @DueAt, @TargetSnapshot, @Status, @CompletedAt, @BonusPoints, @ReminderSentAt)
                """, Args(o));
    }

    public void Update(HabitOccurrence o) => db.Execute(
        """
        UPDATE HabitOccurrences SET Status = @Status, CompletedAt = @CompletedAt, BonusPoints = @BonusPoints, ReminderSentAt = @ReminderSentAt
        WHERE OccurrenceId = @Id
        """, Args(o));

    public int DeleteUnrecorded(int planId, DateTime notBefore) => db.Execute(
        """
        DELETE FROM HabitOccurrences
        WHERE DueAt >= @notBefore
          AND PlanHabitId IN (SELECT PlanHabitId FROM PlanHabits WHERE PlanId = @planId)
          AND NOT EXISTS (SELECT 1 FROM JournalEntries je WHERE je.OccurrenceId = HabitOccurrences.OccurrenceId)
        """, new { planId, notBefore = Sql.Text(notBefore) });

    public int CountRecorded(int planHabitId) => db.QueryFirst<int>(
        """
        SELECT COUNT(*) FROM HabitOccurrences o
        WHERE o.PlanHabitId = @planHabitId AND EXISTS (SELECT 1 FROM JournalEntries je WHERE je.OccurrenceId = o.OccurrenceId)
        """, new { planHabitId });

    private static object Args(HabitOccurrence o) => new
    {
        o.Id, o.PlanHabitId, DueAt = Sql.Text(o.DueAt), o.TargetSnapshot, Status = o.Status.ToString(),
        CompletedAt = Sql.Text(o.CompletedAt), o.BonusPoints, ReminderSentAt = Sql.Text(o.ReminderSentAt)
    };

    private static OccurrenceRecord Map(Row r) => new(
        HabitOccurrence.Restore(r.OccurrenceId, r.PlanHabitId, Sql.DateTimeOf(r.DueAt), r.TargetSnapshot, Sql.EnumOf<OccurrenceStatus>(r.Status),
            r.ActualValue, Sql.OptionalDateTimeOf(r.CompletedAt), r.BonusPoints, Sql.OptionalDateTimeOf(r.ReminderSentAt)),
        r.PlanId, r.PlanName, Sql.EnumOf<PlanStatus>(r.PlanStatus), r.HabitId, r.HabitName, r.Unit,
        r.CategoryId, r.CategoryName, r.CategoryColor, r.DurationMinutes, r.ReminderMinutesBefore);

    private sealed class Row
    {
        public int OccurrenceId { get; init; }
        public int PlanHabitId { get; init; }
        public string DueAt { get; init; } = "";
        public decimal TargetSnapshot { get; init; }
        public string Status { get; init; } = "";
        public string? CompletedAt { get; init; }
        public int BonusPoints { get; init; }
        public string? ReminderSentAt { get; init; }
        public decimal? ActualValue { get; init; }
        public int PlanId { get; init; }
        public string PlanName { get; init; } = "";
        public string PlanStatus { get; init; } = "";
        public int HabitId { get; init; }
        public string HabitName { get; init; } = "";
        public string Unit { get; init; } = "";
        public int CategoryId { get; init; }
        public string CategoryName { get; init; } = "";
        public string CategoryColor { get; init; } = "";
        public int DurationMinutes { get; init; }
        public int? ReminderMinutesBefore { get; init; }
    }
}

internal sealed class JournalRepository(DbSession db) : IJournalRepository
{
    public DailyJournal? FindByDate(int userId, DateOnly date)
    {
        var journal = db.QueryFirst<JournalRow>(
            "SELECT JournalId, UserId, JournalDate, Note FROM DailyJournals WHERE UserId = @userId AND JournalDate = @date",
            new { userId, date = Sql.Text(date) });
        if (journal is null)
            return null;
        var entries = db.Query<EntryRow>(
                "SELECT OccurrenceId, ActualValue, RecordedAt, Note FROM JournalEntries WHERE JournalId = @JournalId ORDER BY RecordedAt",
                new { journal.JournalId })
            .Select(e => JournalEntry.Restore(e.OccurrenceId, e.ActualValue, Sql.DateTimeOf(e.RecordedAt), e.Note));
        return DailyJournal.Restore(journal.JournalId, journal.UserId, Sql.DateOf(journal.JournalDate), journal.Note, entries);
    }

    public IReadOnlyList<JournalSummary> ListSummaries(int userId) => db.Query<SummaryRow>(
            """
            SELECT j.JournalId, j.JournalDate, COUNT(je.OccurrenceId) AS EntryCount,
                   COALESCE(SUM(CASE WHEN je.ActualValue >= o.TargetSnapshot THEN 1 ELSE 0 END), 0) AS DoneCount
            FROM DailyJournals j
            LEFT JOIN JournalEntries je ON je.JournalId = j.JournalId
            LEFT JOIN HabitOccurrences o ON o.OccurrenceId = je.OccurrenceId
            WHERE j.UserId = @userId
            GROUP BY j.JournalId
            ORDER BY j.JournalDate DESC
            """, new { userId })
        .Select(r => new JournalSummary(r.JournalId, Sql.DateOf(r.JournalDate), r.EntryCount, r.DoneCount))
        .ToList();

    public void Save(DailyJournal journal)
    {
        if (journal.Id == 0)
            journal.Id = db.Insert(
                "INSERT INTO DailyJournals (UserId, JournalDate, Note, CreatedAt) VALUES (@UserId, @JournalDate, @Note, @CreatedAt)",
                new { journal.UserId, JournalDate = Sql.Text(journal.JournalDate), journal.Note, CreatedAt = Sql.Text(DateTime.Now) });
        else
            db.Execute("UPDATE DailyJournals SET Note = @Note WHERE JournalId = @Id", new { journal.Id, journal.Note });
        foreach (var e in journal.Entries)
            db.Execute(
                """
                INSERT INTO JournalEntries (JournalId, OccurrenceId, ActualValue, RecordedAt, Note)
                VALUES (@JournalId, @OccurrenceId, @ActualValue, @RecordedAt, @Note)
                ON CONFLICT (JournalId, OccurrenceId) DO UPDATE
                SET ActualValue = excluded.ActualValue, RecordedAt = excluded.RecordedAt, Note = excluded.Note
                """, new { JournalId = journal.Id, e.OccurrenceId, e.ActualValue, RecordedAt = Sql.Text(e.RecordedAt), e.Note });
    }

    private sealed class JournalRow
    {
        public int JournalId { get; init; }
        public int UserId { get; init; }
        public string JournalDate { get; init; } = "";
        public string? Note { get; init; }
    }

    private sealed class EntryRow
    {
        public int OccurrenceId { get; init; }
        public decimal ActualValue { get; init; }
        public string RecordedAt { get; init; } = "";
        public string? Note { get; init; }
    }

    private sealed class SummaryRow
    {
        public int JournalId { get; init; }
        public string JournalDate { get; init; } = "";
        public int EntryCount { get; init; }
        public int DoneCount { get; init; }
    }
}
