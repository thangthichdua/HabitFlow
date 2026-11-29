namespace HabitFlow.Domain;

/// <summary>
/// Nhật ký của một ngày viết. Chỉ nhật ký hôm nay được ghi; nó nhận kết quả của lượt hôm nay và lượt ghi bù
/// trong CatchUpDays ngày trước. Một lượt có thể nằm ở nhiều nhật ký (ghi rồi ghi bù) → n–n qua JournalEntry.
/// </summary>
public sealed class DailyJournal
{
    private readonly List<JournalEntry> _entries = [];

    public int Id { get; internal set; }
    public int UserId { get; }
    public DateOnly JournalDate { get; }
    public string? Note { get; private set; }
    public IReadOnlyList<JournalEntry> Entries => _entries.AsReadOnly();

    public DailyJournal(int userId, DateOnly journalDate, string? note = null)
    {
        UserId = userId;
        JournalDate = journalDate;
        Note = ValidNote(note);
    }

    public void EditNote(string? note, DateTime now)
    {
        EnsureWritable(now);
        Note = ValidNote(note);
    }

    public JournalEntry Record(HabitOccurrence occurrence, decimal actual, DateTime now, string? note = null)
    {
        EnsureWritable(now);
        occurrence.RecordResult(actual, now);
        var entry = _entries.Find(e => e.OccurrenceId == occurrence.Id);
        if (entry is null)
            _entries.Add(entry = new JournalEntry(occurrence.Id, actual, now, note));
        else
            entry.Update(actual, now, note);
        return entry;
    }

    internal static DailyJournal Restore(int id, int userId, DateOnly journalDate, string? note, IEnumerable<JournalEntry> entries)
    {
        var journal = new DailyJournal(userId, journalDate, note) { Id = id };
        journal._entries.AddRange(entries);
        return journal;
    }

    private void EnsureWritable(DateTime now)
    {
        if (JournalDate != DateOnly.FromDateTime(now))
            throw new BusinessRuleException("BR04", "Chỉ được ghi vào nhật ký hôm nay; nhật ký các ngày trước chỉ để xem lại.");
    }

    private static string? ValidNote(string? note) => Text.Optional(note, nameof(Note), "Ghi chú", 500);
}
