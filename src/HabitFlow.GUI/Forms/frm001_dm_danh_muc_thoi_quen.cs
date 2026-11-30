using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>
/// F2 – Master–Detail: danh mục do người dùng tự tạo và sắp xếp (trái), thói quen của danh mục đang chọn (phải).
/// BR09: phải có danh mục trước khi tạo thói quen; không xóa danh mục còn thói quen.
/// </summary>
public sealed class frm001_dm_danh_muc_thoi_quen : ChildForm
{
    private readonly DataGridView _categories = Theme.Grid();
    private readonly TextBox _categoryName = Theme.TextBox(200);
    private readonly Panel _swatch = new() { Width = 28, Height = 24, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 3, 6, 0) };
    private readonly DataGridView _habits = Theme.Grid();
    private readonly Label _habitsTitle = Theme.SectionTitle("THÓI QUEN");
    private readonly TextBox _habitName = Theme.TextBox(200);
    private readonly ComboBox _habitCategory = Theme.Combo(160);
    private readonly TextBox _unit = Theme.TextBox(90);
    private readonly NumericUpDown _defaultTarget = Theme.Number(0.01m, 100000, 2, 90);
    private readonly Button _archive;
    private readonly Label _empty = Theme.Hint("Người dùng mới: hãy tạo danh mục trước, sau đó thêm thói quen vào danh mục.", Theme.Primary);
    private readonly Guard _habitGuard;
    private IReadOnlyList<CategorySummary> _categoryList = [];
    private IReadOnlyList<Habit> _habitList = [];
    private bool _loading;

    public frm001_dm_danh_muc_thoi_quen(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("Name", _categoryName).Field("Color", _swatch);
        _habitGuard = new Guard(this).Field("Name", _habitName).Field("Unit", _unit).Field("DefaultTarget", _defaultTarget).Field("CategoryId", _habitCategory);
        _swatch.BackColor = Theme.ColorOf(HabitCategory.DefaultColor, Theme.Primary);
        _defaultTarget.Value = 1;

        _categories.Column("Order", "#", 25, numeric: true);
        _categories.Column("Name", "Tên danh mục", 140);
        _categories.Column("Color", "Màu", 45);
        _categories.Column("Count", "Số thói quen", 70, numeric: true);
        _categories.SelectionChanged += (_, _) => { if (!_loading) ShowCategory(); };

        var pickColor = Theme.SecondaryButton("Chọn màu…", (_, _) => PickColor());
        var categoryEditor = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Bottom, BackColor = Theme.Panel, Padding = new Padding(10, 6, 10, 8), WrapContents = false };
        categoryEditor.Controls.AddRange([
            Theme.Row(Theme.FieldLabel("Tên danh mục"), _categoryName),
            Theme.Row(Theme.FieldLabel("Màu"), _swatch, pickColor),
            Theme.Row(
                Theme.PrimaryButton("Thêm", (_, _) => AddCategory()),
                Theme.SecondaryButton("Lưu", (_, _) => SaveCategory()),
                Theme.DangerButton("Xóa", (_, _) => DeleteCategory()),
                Theme.SecondaryButton("▲", (_, _) => MoveCategory(-1)),
                Theme.SecondaryButton("▼", (_, _) => MoveCategory(1))),
        ]);
        var left = new Panel { Dock = DockStyle.Left, Width = 420, Padding = new Padding(0, 0, 12, 0) };
        left.Controls.AddRange([_categories, categoryEditor, Theme.SectionTitle("DANH MỤC").Also(l => l.Dock = DockStyle.Top)]);

        _habits.Column("Name", "Tên thói quen", 140);
        _habits.Column("Unit", "Đơn vị", 60);
        _habits.Column("Target", "Mục tiêu mặc định", 80, numeric: true);
        _habits.Column("State", "Trạng thái", 80);
        _habits.SelectionChanged += (_, _) => { if (!_loading) ShowHabit(); };

        _archive = Theme.SecondaryButton("Lưu trữ / Bỏ lưu trữ", (_, _) => ToggleArchive());
        var quickCategory = Theme.SecondaryButton("+", (_, _) => QuickCategory());
        quickCategory.Padding = new Padding(4, 0, 4, 0);
        var habitEditor = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Bottom, BackColor = Theme.Panel, Padding = new Padding(10, 6, 10, 8), WrapContents = false };
        habitEditor.Controls.AddRange([
            Theme.SectionTitle("Thông tin thói quen"),
            Theme.Row(Theme.FieldLabel("Tên thói quen"), _habitName, Theme.FieldLabel("Danh mục"), _habitCategory, quickCategory),
            Theme.Row(Theme.FieldLabel("Đơn vị"), _unit, Theme.FieldLabel("Mục tiêu mặc định"), _defaultTarget),
            Theme.Row(
                Theme.PrimaryButton("Thêm mới", (_, _) => AddHabit()),
                Theme.SecondaryButton("Lưu", (_, _) => SaveHabit()),
                _archive),
        ]);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.AddRange([_habits, habitEditor, _habitsTitle.Also(l => l.Dock = DockStyle.Top)]);

        Controls.Add(right);
        Controls.Add(left);
        Controls.Add(_empty.Also(l => l.Dock = DockStyle.Top));
        Controls.Add(Theme.Heading("Danh mục & thói quen").Also(l => l.Dock = DockStyle.Top));
    }

    private int? SelectedCategoryId => _categories.CurrentRow?.Tag as int?;

    private int? SelectedHabitId => _habits.CurrentRow?.Tag as int?;

    public override void Reload() => LoadAll(SelectedCategoryId, SelectedHabitId);

    private void LoadAll(int? categoryId, int? habitId = null)
    {
        if (!Guard.Run(() =>
            {
                _categoryList = Services.Categories.List(Session);
                _habitList = Services.Habits.List(Session);
            }))
            return;
        _loading = true;
        _categories.Rows.Clear();
        var order = 1;
        foreach (var summary in _categoryList)
        {
            var index = _categories.Rows.Add(order++, summary.Category.Name, "", summary.HabitCount);
            var row = _categories.Rows[index];
            row.Tag = summary.Category.Id;
            var color = Theme.ColorOf(summary.Category.Color, Theme.Primary);
            row.Cells["Color"].Style.BackColor = row.Cells["Color"].Style.SelectionBackColor = color;
            if (summary.Category.Id == categoryId)
                _categories.CurrentCell = row.Cells["Name"];
        }
        _habitCategory.Fill(_categoryList.Select(c => new Choice(c.Category.Id, c.Category.Name)));
        _empty.Visible = _categoryList.Count == 0;
        _loading = false;
        if (categoryId is null && _categories.Rows.Count > 0)
            _categories.CurrentCell = _categories.Rows[0].Cells["Name"];
        ShowCategory(habitId);
    }

    private void ShowCategory(int? habitId = null)
    {
        var summary = _categoryList.FirstOrDefault(c => c.Category.Id == SelectedCategoryId);
        _categoryName.Text = summary?.Category.Name ?? "";
        _swatch.BackColor = Theme.ColorOf(summary?.Category.Color ?? HabitCategory.DefaultColor, Theme.Primary);
        _habitsTitle.Text = summary is null ? "THÓI QUEN" : $"THÓI QUEN TRONG \"{summary.Category.Name}\"";

        _loading = true;
        _habits.Rows.Clear();
        foreach (var habit in _habitList.Where(h => h.CategoryId == summary?.Category.Id))
        {
            var index = _habits.Rows.Add(habit.Name, habit.Unit, Theme.Number(habit.DefaultTarget), habit.IsArchived ? "Đã lưu trữ" : "Đang dùng");
            var row = _habits.Rows[index];
            row.Tag = habit.Id;
            if (habit.IsArchived)
                row.DefaultCellStyle.ForeColor = Theme.Muted;
            if (habit.Id == habitId)
                _habits.CurrentCell = row.Cells[0];
        }
        _loading = false;
        if (habitId is null)
            _habits.ClearSelection();
        ShowHabit();
    }

    private void ShowHabit()
    {
        var habit = _habitList.FirstOrDefault(h => h.Id == SelectedHabitId && _habits.SelectedRows.Count > 0);
        _habitName.Text = habit?.Name ?? "";
        _unit.Text = habit?.Unit ?? "";
        _defaultTarget.Value = Math.Clamp(habit?.DefaultTarget ?? 1, _defaultTarget.Minimum, _defaultTarget.Maximum);
        _habitCategory.Fill(_habitCategory.Items.Cast<Choice>().ToList(), habit?.CategoryId ?? SelectedCategoryId);
        _archive.Text = habit?.IsArchived == true ? "Bỏ lưu trữ" : "Lưu trữ";
        _archive.Enabled = habit != null;
    }

    private void PickColor()
    {
        using var dialog = new ColorDialog { Color = _swatch.BackColor, FullOpen = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _swatch.BackColor = dialog.Color;
    }

    private void AddCategory()
    {
        var id = 0;
        if (Guard.Run(() => id = Services.Categories.Create(Session, _categoryName.Text, Theme.Html(_swatch.BackColor)).Id))
            LoadAll(id);
    }

    private void SaveCategory()
    {
        if (SelectedCategoryId is not int id)
            return;
        if (Guard.Run(() => Services.Categories.Update(Session, id, _categoryName.Text, Theme.Html(_swatch.BackColor)), "Đã lưu danh mục."))
            LoadAll(id);
    }

    private void DeleteCategory()
    {
        if (SelectedCategoryId is not int id || !Guard.Confirm($"Xóa danh mục \"{_categoryName.Text}\"?"))
            return;
        if (Guard.Run(() => Services.Categories.Delete(Session, id)))
            LoadAll(null);
    }

    private void MoveCategory(int direction)
    {
        if (SelectedCategoryId is int id && Guard.Run(() => Services.Categories.Move(Session, id, direction)))
            LoadAll(id);
    }

    private void QuickCategory()
    {
        if (Prompt.Ask(this, "Tạo nhanh danh mục", "Tên danh mục mới") is not { } name)
            return;
        var id = 0;
        if (Guard.Run(() => id = Services.Categories.Create(Session, name).Id))
        {
            var habitId = SelectedHabitId;
            LoadAll(SelectedCategoryId, habitId);
            _habitCategory.Fill(_habitCategory.Items.Cast<Choice>().ToList(), id);
        }
    }

    private void AddHabit()
    {
        if (_habitCategory.SelectedId() is not int categoryId)
        {
            _habitGuard.Show("Hãy tạo danh mục trước khi thêm thói quen.", MessageBoxIcon.Warning);
            return;
        }
        var id = 0;
        if (_habitGuard.Run(() => id = Services.Habits.Create(Session, categoryId, _habitName.Text, _unit.Text, _defaultTarget.Value).Id))
            LoadAll(categoryId, id);
    }

    private void SaveHabit()
    {
        if (SelectedHabitId is not int id || _habits.SelectedRows.Count == 0)
        {
            _habitGuard.Show("Hãy chọn thói quen cần sửa trong danh sách, hoặc bấm Thêm mới.", MessageBoxIcon.Information);
            return;
        }
        if (_habitCategory.SelectedId() is not int categoryId)
            return;
        if (_habitGuard.Run(() => Services.Habits.Update(Session, id, categoryId, _habitName.Text, _unit.Text, _defaultTarget.Value), "Đã lưu thói quen."))
            LoadAll(categoryId, id);
    }

    private void ToggleArchive()
    {
        if (SelectedHabitId is not int id || _habitList.FirstOrDefault(h => h.Id == id) is not { } habit)
            return;
        if (_habitGuard.Run(() => Services.Habits.SetArchived(Session, id, !habit.IsArchived)))
            LoadAll(SelectedCategoryId, id);
    }
}
