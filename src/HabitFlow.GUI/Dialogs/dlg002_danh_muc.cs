using HabitFlow.BLL;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;

namespace HabitFlow.GUI.Dialogs;

/// <summary>
/// F2.1 – quản lý danh mục do người dùng tự tạo: thêm, đổi tên/màu, sắp xếp lên/xuống, xóa (BR09: chặn khi còn thói quen).
/// </summary>
public sealed class dlg002_danh_muc : ModalForm
{
    private readonly AppServices _services;
    private readonly frmMain _shell;
    private readonly Guard _guard;
    private readonly Stack _list = new() { BackColor = Theme.Surface, Gap = Theme.S(2) };
    private readonly TextField _name = new("Tên danh mục", "vd. Sức khỏe");
    private readonly SwatchPicker _color = new();
    private readonly AppButton _save = new("Thêm danh mục", ButtonKind.Primary, Icons.Add);
    private readonly AppButton _clear = new("Bỏ chọn", ButtonKind.Ghost);
    private readonly Label _formTitle;
    private int? _editing;

    public bool Changed { get; private set; }

    public dlg002_danh_muc(AppServices services, frmMain shell)
        : base("Danh mục", "Nhóm các thói quen theo lĩnh vực; thứ tự ở đây là thứ tự hiển thị khắp ứng dụng.", 600, 700)
    {
        _services = services;
        _shell = shell;
        _guard = new Guard(this).Field("Name", _name).Field("Color", _name);
        _formTitle = new SectionLabel("THÊM DANH MỤC");
        Content.Add(new SectionLabel("DANH SÁCH"));
        Content.Add(_list);
        Content.Add(_formTitle);
        Content.Add(_name);
        Content.Add(_color);
        var buttons = new FlowLayoutPanel { Height = Theme.S(48), BackColor = Theme.Surface, Padding = new Padding(0, Theme.S(8), 0, 0) };
        buttons.Controls.AddRange([_save, _clear]);
        _clear.Margin = new Padding(Theme.S(8), 0, 0, 0);
        Content.Add(buttons);
        _save.Click += (_, _) => Save();
        _clear.Click += (_, _) => Edit(null);
        var done = AddFooter(new AppButton("Xong", ButtonKind.Primary));
        done.Click += (_, _) => { DialogResult = Changed ? DialogResult.OK : DialogResult.Cancel; Close(); };
        CancelButton = done;
        Reload();
        Edit(null);
    }

    private IReadOnlyList<CategorySummary> _items = [];

    private void Reload()
    {
        if (!_guard.Run(() => _items = _services.Categories.List(_shell.Session)))
            return;
        foreach (Control c in _list.Controls.Cast<Control>().ToList())
            c.Dispose();
        if (_items.Count == 0)
            _list.Add(new EmptyState(Icons.Folder, "Chưa có danh mục", "Tạo danh mục đầu tiên (ví dụ Sức khỏe, Học tập) rồi thêm thói quen vào đó.", height: 170));
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var row = _list.Add(new CategoryRow(item, i == 0, i == _items.Count - 1, item.Category.Id == _editing));
            row.Action += (_, action) => BeginInvoke(() => OnRowAction(item, action)); // dòng sẽ bị dựng lại, không xử lý trong chính sự kiện của nó
        }
    }

    private void OnRowAction(CategorySummary item, string action)
    {
        var id = item.Category.Id;
        switch (action)
        {
            case "up" or "down":
                if (_guard.Run(() => _services.Categories.Move(_shell.Session, id, action == "up" ? -1 : 1)))
                {
                    Changed = true;
                    Reload();
                }
                break;
            case "delete":
                if (ConfirmDialog.Ask(this, "Xóa danh mục?", $"Xóa danh mục \"{item.Category.Name}\"? Danh mục còn thói quen sẽ không xóa được (BR09).", "Xóa", danger: true)
                    && _guard.Run(() => _services.Categories.Delete(_shell.Session, id), $"Đã xóa \"{item.Category.Name}\""))
                {
                    Changed = true;
                    Edit(null);
                }
                break;
            default:
                Edit(item);
                break;
        }
    }

    private void Edit(CategorySummary? item)
    {
        _editing = item?.Category.Id;
        _name.Text = item?.Category.Name ?? "";
        _color.Value = item is null ? ColorTranslator.FromHtml(Theme.CategoryColors[_items.Count % Theme.CategoryColors.Length]) : Theme.ColorOf(item.Category.Color);
        _color.Invalidate();
        _formTitle.Text = item is null ? "THÊM DANH MỤC" : $"SỬA \"{item.Category.Name.ToUpperInvariant()}\"";
        _save.Text = item is null ? "Thêm danh mục" : "Lưu thay đổi";
        _save.Glyph = item is null ? Icons.Add : Icons.Check;
        _clear.Visible = item != null;
        _guard.Clear();
        Reload();
    }

    private void Save()
    {
        var color = Theme.Html(_color.Value);
        var ok = _editing is int id
            ? _guard.Run(() => _services.Categories.Update(_shell.Session, id, _name.Text, color), "Đã lưu danh mục")
            : _guard.Run(() => _services.Categories.Create(_shell.Session, _name.Text, color), $"Đã thêm \"{_name.Text.Trim()}\"");
        if (!ok)
            return;
        Changed = true;
        Edit(null);
        _name.FocusInput();
    }

    /// <summary>Một dòng danh mục: chấm màu, tên, số thói quen; nút lên/xuống/xóa khi rê chuột.</summary>
    private sealed class CategoryRow : PaintedControl
    {
        private readonly CategorySummary _item;
        private readonly bool _first, _last, _selected;
        private readonly Dictionary<string, Rectangle> _hits = [];
        private string? _hover;

        public CategoryRow(CategorySummary item, bool first, bool last, bool selected)
        {
            (_item, _first, _last, _selected) = (item, first, last, selected);
            Height = Theme.S(48);
            Cursor = Cursors.Hand;
        }

        public event EventHandler<string>? Action;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            _hits.Clear();
            var box = new RectangleF(0, 0, Width, Height);
            Draw.Fill(g, box, Theme.S(10), _selected ? Theme.PrimarySoft : Hovered ? Theme.SurfaceAlt : Theme.Surface);
            var color = Theme.ColorOf(_item.Category.Color);
            var dot = new Rectangle(Theme.S(14), (Height - Theme.S(14)) / 2, Theme.S(14), Theme.S(14));
            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, dot);
            Draw.Text(g, _item.Category.Name, Theme.BodyStrong, Theme.Text, new Rectangle(dot.Right + Theme.S(12), 0, Width - Theme.S(220), Height));
            var x = Width - Theme.S(8);
            foreach (var (key, glyph, enabled) in new[] { ("delete", Icons.Delete, true), ("down", Icons.ChevronDown, !_last), ("up", Icons.ChevronUp, !_first) })
            {
                var r = new Rectangle(x - Theme.S(32), (Height - Theme.S(32)) / 2, Theme.S(32), Theme.S(32));
                x = r.X - Theme.S(2);
                if (!enabled || !(Hovered || _selected))
                    continue;
                if (_hover == key)
                    Draw.Fill(g, r, Theme.S(8), Theme.Hover);
                Draw.Glyph(g, glyph, Theme.Icon(9f), key == "delete" && _hover == key ? Theme.Danger : Theme.Text2, r);
                _hits[key] = r;
            }
            Draw.Pill(g, $"{_item.HabitCount} thói quen", Theme.SmallStrong, Theme.Text2, Theme.Hover, x - Theme.S(100), (Height - Theme.S(24)) / 2, Theme.S(24));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = _hits.FirstOrDefault(h => h.Value.Contains(e.Location)).Key;
            if (hit != _hover) { _hover = hit; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Action?.Invoke(this, _hover ?? "edit");
        }
    }
}
