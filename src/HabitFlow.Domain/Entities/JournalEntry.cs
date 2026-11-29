namespace HabitFlow.Domain;

/// <summary>Lớp liên kết n–n DailyJournal ↔ HabitOccurrence: kết quả ghi được trong một ngày viết.</summary>
public sealed class JournalEntry
{
    public int OccurrenceId { get; }
    public decimal ActualValue { get; private set; }
    public DateTime RecordedAt { get; private set; }
    public string? Note { get; private set; }

    internal JournalEntry(int occurrenceId, decimal actualValue, DateTime recordedAt, string? note)
    {
        OccurrenceId = occurrenceId;
        Update(actualValue, recordedAt, note);
    }

    internal static JournalEntry Restore(int occurrenceId, decimal actualValue, DateTime recordedAt, string? note) =>
        new(occurrenceId, actualValue, recordedAt, note);

    internal void Update(decimal actualValue, DateTime recordedAt, string? note)
    {
        if (actualValue < 0)
            throw new ValidationException(nameof(ActualValue), "Kết quả thực tế không được âm.");
        ActualValue = actualValue;
        RecordedAt = recordedAt;
        Note = Text.Optional(note, nameof(Note), "Ghi chú", 200);
    }
}
