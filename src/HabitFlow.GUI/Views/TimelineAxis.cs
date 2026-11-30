namespace HabitFlow.GUI.Views;

/// <summary>Trục giờ chung cho các ngày đang xem. Chỉ các giờ trống liên tiếp mới được thu gọn.</summary>
internal sealed class TimelineAxis
{
    internal readonly record struct Band(int FromHour, int ToHour)
    {
        public bool Folded => ToHour - FromHour > 1;
    }

    private readonly List<Band> _bands = [];
    private readonly float[] _hourOffsets = new float[25];
    public IReadOnlyList<Band> Bands => _bands;
    public float Height => _hourOffsets[24];

    public TimelineAxis(IEnumerable<(double Start, double End)> intervals)
    {
        var busy = new bool[24];
        foreach (var (start, end) in intervals)
            for (var h = (int)Math.Floor(start / 60); h < Math.Ceiling(end / 60); h++)
                busy[h] = true;

        var hasEvents = busy.Contains(true);
        for (var h = 0; h < 24;)
        {
            var next = h + 1;
            if (hasEvents && !busy[h])
                while (next < 24 && !busy[next]) next++;
            _bands.Add(new Band(h, next));
            h = next;
        }
    }

    public void Fit(float availableHeight, float minHourHeight, float maxHourHeight, float gapHeight)
    {
        var gaps = _bands.Count(b => b.Folded);
        var hourHeight = Math.Clamp((availableHeight - gaps * gapHeight) / (_bands.Count - gaps),
            minHourHeight, maxHourHeight);
        foreach (var band in _bands)
        {
            var height = band.Folded ? gapHeight : hourHeight;
            for (var h = band.FromHour + 1; h <= band.ToHour; h++)
                _hourOffsets[h] = _hourOffsets[band.FromHour] + height * (h - band.FromHour) / (band.ToHour - band.FromHour);
        }
    }

    public float Offset(double minute)
    {
        if (minute >= 1440) return Height;
        var h = (int)(minute / 60);
        return _hourOffsets[h] + (float)((minute - h * 60) / 60) * (_hourOffsets[h + 1] - _hourOffsets[h]);
    }
}
