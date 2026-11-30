using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>
/// Thanh điều hướng trái: logo, nút tạo nhanh, các trang (trạng thái đang chọn rõ ràng), thẻ người dùng + đăng xuất.
/// Tự vẽ toàn bộ để kiểm soát khoảng cách và trạng thái rê chuột.
/// </summary>
public sealed class Sidebar : PaintedControl
{
    public sealed record Item(string Key, string Glyph, string Text, string? Shortcut = null);

    private readonly List<Item> _items = [];
    private readonly Dictionary<string, Rectangle> _hits = [];
    private string? _hover;
    private string _userName = "", _userRole = "";
    private readonly ToolTip _tip = new() { InitialDelay = 400 };

    public Sidebar()
    {
        Width = Theme.S(240);
        Dock = DockStyle.Left;
        BackColor = Theme.Sidebar;
    }

    public event EventHandler<string>? Navigate;
    public event EventHandler? QuickAdd;
    public event EventHandler? Logout;

    public string SelectedKey { get; private set; } = "";

    public bool ShowQuickAdd { get; set; } = true;

    public void SetItems(IEnumerable<Item> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Invalidate();
    }

    public void SetUser(string name, string role)
    {
        (_userName, _userRole) = (name, role);
        Invalidate();
    }

    public void Select(string key)
    {
        SelectedKey = key;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.Sidebar);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        _hits.Clear();
        var pad = Theme.S(16);
        var w = Width - pad * 2;

        // Logo
        var logo = new Rectangle(pad + Theme.S(4), Theme.S(22), Theme.S(34), Theme.S(34));
        Draw.Fill(g, logo, Theme.S(10), Theme.Primary);
        Draw.Glyph(g, Icons.Check, Theme.Icon(12f), Color.White, logo);
        Draw.Text(g, "HabitFlow", Theme.Title, Theme.Text, new Rectangle(logo.Right + Theme.S(10), logo.Y - Theme.S(2), w, Theme.S(20)));
        Draw.Text(g, "Mục tiêu & thói quen", Theme.Caption, Theme.Muted, new Rectangle(logo.Right + Theme.S(10), logo.Y + Theme.S(17), w, Theme.S(16)));

        var y = Theme.S(78);
        if (ShowQuickAdd)
        {
            var add = new Rectangle(pad, y, w, Theme.S(38));
            Draw.Fill(g, add, Theme.S(Theme.RadiusControl), _hover == "+" ? Theme.Accent.SoftStrong : Theme.PrimarySoft);
            Draw.Glyph(g, Icons.Add, Theme.Icon(9.75f), Theme.OnPrimarySoft, new Rectangle(add.X + Theme.S(12), add.Y, Theme.S(16), add.Height));
            Draw.Text(g, "Thói quen mới", Theme.BodyStrong, Theme.OnPrimarySoft, new Rectangle(add.X + Theme.S(36), add.Y, w - Theme.S(80), add.Height));
            Draw.Text(g, "Ctrl+N", Theme.Caption, Draw.Blend(Theme.OnPrimarySoft, Theme.PrimarySoft, 0.35),
                new Rectangle(add.X, add.Y, w - Theme.S(12), add.Height), Draw.Right);
            _hits["+"] = add;
            y = add.Bottom + Theme.S(22);
        }

        Draw.Text(g, "KHÔNG GIAN", Theme.Caption, Theme.Muted, new Rectangle(pad + Theme.S(10), y, w, Theme.S(16)));
        y += Theme.S(24);
        foreach (var item in _items)
        {
            var row = new Rectangle(pad, y, w, Theme.S(40));
            var active = item.Key == SelectedKey;
            if (active || _hover == item.Key)
                Draw.Fill(g, row, Theme.S(Theme.RadiusControl), active ? Theme.Surface : Theme.Hover);
            if (active)
            {
                Draw.Stroke(g, row, Theme.S(Theme.RadiusControl), Theme.Border);
                Draw.Fill(g, new RectangleF(row.X - Theme.S(8), row.Y + Theme.S(10), Theme.S(3), row.Height - Theme.S(20)), Theme.S(2), Theme.Primary);
            }
            var color = active ? Theme.Primary : Theme.Text2;
            Draw.Glyph(g, item.Glyph, Theme.Icon(10.5f), color, new Rectangle(row.X + Theme.S(12), row.Y, Theme.S(18), row.Height));
            Draw.Text(g, item.Text, active ? Theme.BodyStrong : Theme.Body, active ? Theme.Text : Theme.Text2,
                new Rectangle(row.X + Theme.S(42), row.Y, w - Theme.S(80), row.Height));
            if (item.Shortcut != null && (_hover == item.Key || active))
                Draw.Text(g, item.Shortcut, Theme.Caption, Theme.Muted, new Rectangle(row.X, row.Y, w - Theme.S(12), row.Height), Draw.Right);
            _hits[item.Key] = row;
            y = row.Bottom + Theme.S(4);
        }

        // Thẻ người dùng
        var card = new Rectangle(pad, Height - Theme.S(76), w, Theme.S(56));
        using (var pen = new Pen(Theme.Divider))
            g.DrawLine(pen, pad, card.Y - Theme.S(12), Width - pad, card.Y - Theme.S(12));
        var avatar = new Rectangle(card.X + Theme.S(4), card.Y + Theme.S(10), Theme.S(36), Theme.S(36));
        using (var brush = new SolidBrush(Draw.Tint(Theme.Primary, 0.8)))
            g.FillEllipse(brush, avatar);
        Draw.Text(g, Draw.Initials(_userName), Theme.SmallStrong, Theme.OnPrimarySoft, avatar, Draw.Center);
        Draw.Text(g, _userName, Theme.BodyStrong, Theme.Text, new Rectangle(avatar.Right + Theme.S(10), avatar.Y - Theme.S(1), w - Theme.S(90), Theme.S(20)));
        Draw.Text(g, _userRole, Theme.Caption, Theme.Muted, new Rectangle(avatar.Right + Theme.S(10), avatar.Y + Theme.S(18), w - Theme.S(90), Theme.S(16)));
        var logout = new Rectangle(card.Right - Theme.S(34), card.Y + Theme.S(12), Theme.S(32), Theme.S(32));
        if (_hover == "logout")
            Draw.Fill(g, logout, Theme.S(8), Theme.Hover);
        Draw.Glyph(g, Icons.Logout, Theme.Icon(10f), _hover == "logout" ? Theme.Danger : Theme.Text2, logout);
        _hits["logout"] = logout;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = _hits.FirstOrDefault(h => h.Value.Contains(e.Location)).Key;
        if (hit == _hover)
            return;
        _hover = hit;
        Cursor = hit is null ? Cursors.Default : Cursors.Hand;
        _tip.SetToolTip(this, hit == "logout" ? "Đăng xuất" : null);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = null; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        switch (_hover)
        {
            case null: return;
            case "+": QuickAdd?.Invoke(this, EventArgs.Empty); break;
            case "logout": Logout?.Invoke(this, EventArgs.Empty); break;
            default: Navigate?.Invoke(this, _hover); break;
        }
    }
}
