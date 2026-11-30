namespace HabitFlow.GUI.Views;

/// <summary>Chỉ chia cột cho các lượt thực sự trùng thời gian.</summary>
internal static class TimelineLayout
{
    internal sealed record Placement(int Index, double Start, double End, int Column)
    {
        public int ColumnCount { get; set; }
        public int ColumnSpan { get; set; } = 1;
    }

    // Khoảng nửa mở [Start, End) tính bằng phút kể từ đầu ngày.
    public static IReadOnlyList<Placement> Arrange(IReadOnlyList<(double Start, double End)> intervals)
    {
        var result = new List<Placement>();
        var group = new List<Placement>();
        var columns = new List<double>();
        var groupEnd = double.NegativeInfinity;
        foreach (var index in Enumerable.Range(0, intervals.Count)
                     .OrderBy(i => intervals[i].Start).ThenByDescending(i => intervals[i].End).ThenBy(i => i))
        {
            var (start, end) = intervals[index];
            if (start >= groupEnd)
            {
                FinishGroup();
                group.Clear();
                columns.Clear();
            }
            var column = columns.FindIndex(bottom => bottom <= start);
            if (column < 0)
            {
                column = columns.Count;
                columns.Add(end);
            }
            else
                columns[column] = end;
            var placement = new Placement(index, start, end, column);
            group.Add(placement);
            result.Add(placement);
            groupEnd = Math.Max(groupEnd, end);
        }
        FinishGroup();
        return result;

        void FinishGroup()
        {
            foreach (var item in group)
            {
                item.ColumnCount = columns.Count;
                // Tận dụng các cột trống bên phải nếu không va vào thẻ khác trong cùng nhóm.
                for (var column = item.Column + 1; column < columns.Count; column++)
                {
                    if (group.Any(other => other.Column == column && other.Start < item.End && item.Start < other.End))
                        break;
                    item.ColumnSpan++;
                }
            }
        }
    }
}
