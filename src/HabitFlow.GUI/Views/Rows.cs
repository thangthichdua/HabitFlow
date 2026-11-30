using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Views;

/// <summary>Dòng mục tiêu gọn trên Dashboard: tên, kỳ hạn, thanh tiến độ, phần trăm.</summary>
public sealed class GoalRow : PaintedControl
{
    private readonly GoalProgress _goal;
    private readonly DateOnly _today;
    private float _shown;

    public GoalRow(GoalProgress goal, DateOnly today)
    {
        (_goal, _today) = (goal, today);
        Height = Theme.S(62);
        Cursor = Cursors.Hand;
        Animator.Value(this, $"goal.{goal.Plan.Id}", (float)(goal.Percent / 100m), v => { _shown = v; Invalidate(); });
    }

    public GoalProgress Goal => _goal;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        if (Hovered)
            Draw.Fill(g, new RectangleF(0, 0, Width, Height), Theme.S(10), Theme.SurfaceAlt);
        var pad = Theme.S(8);
        var plan = _goal.Plan;
        var (pf, pb) = GoalCard.PriorityColors(plan.Priority);
        var flag = new Rectangle(pad, Theme.S(10), Theme.S(28), Theme.S(28));
        Draw.Fill(g, flag, Theme.S(8), pb);
        Draw.Glyph(g, Icons.Flag, Theme.Icon(9f), pf, flag);
        var x = flag.Right + Theme.S(12);
        var w = Width - x - pad;
        Draw.Text(g, plan.Name, Theme.BodyStrong, Theme.Text, new Rectangle(x, Theme.S(7), w - Theme.S(56), Theme.S(20)));
        Draw.Text(g, Format.Percent(_goal.Percent), Theme.BodyStrong, Theme.Text, new Rectangle(x, Theme.S(7), w, Theme.S(20)), Draw.Right);
        Draw.Text(g, $"{Format.Deadline(plan.StartDate, plan.EndDate, _today)} · {_goal.Stats.Done}/{_goal.Total} lượt", Theme.Caption, Theme.Muted,
            new Rectangle(x, Theme.S(26), w, Theme.S(16)));
        ProgressLine.PaintBar(g, new RectangleF(x, Theme.S(46), w, Theme.S(6)), _shown, Theme.Primary);
    }
}

/// <summary>Danh sách chuỗi ngày đang giữ (🔥) của các thói quen.</summary>
public sealed class StreakList : PaintedControl
{
    private IReadOnlyList<HabitBoardItem> _items = [];

    public void SetData(IReadOnlyList<HabitBoardItem> items)
    {
        _items = items;
        Height = Math.Max(1, items.Count) * Theme.S(50);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        if (_items.Count == 0)
        {
            Draw.Text(g, "Hoàn thành một lượt để bắt đầu chuỗi ngày đầu tiên.", Theme.Small, Theme.Muted, ClientRectangle, Draw.Center);
            return;
        }
        var best = Math.Max(1, _items.Max(i => i.Streak.Longest));
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var y = i * Theme.S(50);
            var color = Theme.ColorOf(item.Category.Color);
            var bubble = new Rectangle(0, y + Theme.S(7), Theme.S(36), Theme.S(36));
            Draw.Fill(g, bubble, Theme.S(11), Draw.Tint(color, 0.86));
            Draw.Glyph(g, HabitIcons.Emoji(item.Habit.Icon), Theme.Emoji(11.25f), color, bubble);
            var x = bubble.Right + Theme.S(12);
            Draw.Text(g, item.Habit.Name, Theme.BodyStrong, Theme.Text, new Rectangle(x, y + Theme.S(6), Width - x - Theme.S(70), Theme.S(20)));
            Draw.Text(g, $"Dài nhất {item.Streak.Longest} lượt", Theme.Caption, Theme.Muted, new Rectangle(x, y + Theme.S(25), Width - x - Theme.S(70), Theme.S(16)));
            var text = $"{item.Streak.Current}";
            var tw = Draw.Measure(text, Theme.Title).Width;
            Draw.Text(g, text, Theme.Title, Theme.Flame, new Rectangle(Width - tw, y, tw, Theme.S(50)), Draw.Right);
            Draw.Glyph(g, "🔥", Theme.Emoji(11.25f), Theme.Flame, new Rectangle(Width - tw - Theme.S(24), y, Theme.S(22), Theme.S(50)));
            _ = best;
        }
    }
}
