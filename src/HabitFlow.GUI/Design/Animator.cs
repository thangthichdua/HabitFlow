namespace HabitFlow.GUI.Design;

/// <summary>
/// Một bộ đếm thời gian chung cho mọi chuyển động nhỏ (thanh tiến độ, nút đánh dấu, toast).
/// Mỗi (đối tượng, khóa) chỉ có một chuyển động: gọi lại sẽ thay chuyển động cũ.
/// </summary>
public static class Animator
{
    private sealed record Tween(object Owner, string Key, DateTime Start, double Duration, Action<double> Step, Action? Done);

    private static readonly List<Tween> Running = [];
    private static readonly System.Windows.Forms.Timer Clock = new() { Interval = 15 };

    static Animator() => Clock.Tick += (_, _) => Tick();

    public static void Run(object owner, string key, double durationMs, Action<double> step, Action? done = null)
    {
        // Bộ đếm chỉ chạy trên luồng giao diện; lời gọi từ luồng khác được chuyển về.
        if (owner is Control { IsHandleCreated: true, InvokeRequired: true } control)
        {
            control.BeginInvoke(() => Run(owner, key, durationMs, step, done));
            return;
        }
        Running.RemoveAll(t => ReferenceEquals(t.Owner, owner) && t.Key == key);
        Running.Add(new Tween(owner, key, DateTime.UtcNow, Math.Max(1, durationMs), step, done));
        Clock.Start();
    }

    /// <summary>Hàm làm mượt "ease-out cubic": nhanh lúc đầu, chậm dần cuối.</summary>
    public static double EaseOut(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private static void Tick()
    {
        var now = DateTime.UtcNow;
        foreach (var tween in Running.ToList())
        {
            if (tween.Owner is Control { IsDisposed: true })
            {
                Running.Remove(tween);
                continue;
            }
            var t = Math.Min(1, (now - tween.Start).TotalMilliseconds / tween.Duration);
            tween.Step(EaseOut(t));
            if (t >= 1)
            {
                Running.Remove(tween);
                tween.Done?.Invoke();
            }
        }
        if (Running.Count == 0)
            Clock.Stop();
    }
}
