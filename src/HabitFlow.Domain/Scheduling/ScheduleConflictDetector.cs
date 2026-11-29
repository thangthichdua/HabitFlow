namespace HabitFlow.Domain;

/// <summary>Khung giờ [Start, End) của một lượt; hai khung chỉ chạm mép (08:00 kết thúc, 08:00 bắt đầu) là không trùng.</summary>
public readonly record struct TimeSlot(DateTime Start, DateTime End, string Label)
{
    public bool Overlaps(TimeSlot other) => Start < other.End && other.Start < End;

    public string Describe() =>
        $"\"{Label}\" {Start:HH:mm}–{End:HH:mm} {Start.ToString("dddd dd/MM/yyyy", Text.Vietnamese)}";
}

public sealed record ScheduleConflict(TimeSlot Candidate, TimeSlot Other)
{
    public string Describe() => $"Trùng khung giờ: {Candidate.Describe()} chồng với {Other.Describe()}.";
}

/// <summary>BR02 – chống trùng lịch giữa các lượt sắp thêm với nhau và với các lượt đã có của cùng người dùng.</summary>
public static class ScheduleConflictDetector
{
    /// <summary>
    /// Quét theo giờ bắt đầu, giữ khung có giờ kết thúc muộn nhất đã gặp: khung đang xét trùng với một khung trước đó
    /// khi và chỉ khi nó bắt đầu trước giờ kết thúc muộn nhất ấy. Các khung đã có vốn không trùng nhau nên chỉ báo
    /// cặp có ít nhất một khung mới. O(n log n).
    /// </summary>
    public static ScheduleConflict? FindFirst(IEnumerable<TimeSlot> existing, IEnumerable<TimeSlot> candidates)
    {
        var slots = existing.Select(slot => (Slot: slot, IsNew: false))
            .Concat(candidates.Select(slot => (Slot: slot, IsNew: true)))
            .OrderBy(x => x.Slot.Start)
            .ThenBy(x => x.Slot.End);

        (TimeSlot Slot, bool IsNew)? latest = null;
        foreach (var current in slots)
        {
            if (latest is { } previous && current.Slot.Start < previous.Slot.End && (current.IsNew || previous.IsNew))
                return current.IsNew
                    ? new ScheduleConflict(current.Slot, previous.Slot)
                    : new ScheduleConflict(previous.Slot, current.Slot);
            if (latest is null || current.Slot.End > latest.Value.Slot.End)
                latest = current;
        }
        return null;
    }

    public static void EnsureNone(IEnumerable<TimeSlot> existing, IEnumerable<TimeSlot> candidates)
    {
        if (FindFirst(existing, candidates) is { } conflict)
            throw new ScheduleConflictException(conflict);
    }
}
