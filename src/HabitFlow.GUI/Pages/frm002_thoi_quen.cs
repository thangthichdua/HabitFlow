using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Dialogs;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F2 – Thói quen: lọc theo danh mục (chip) và tìm kiếm, lưới thẻ thói quen (icon, lịch, tiến độ tuần, chuỗi ngày,
/// nút hoàn thành hôm nay), menu từng thẻ (sửa, lịch sử, lưu trữ, xóa), quản lý danh mục.
/// </summary>
public sealed class frm002_thoi_quen : Page
{
    private string _chip = "all";
    private string _search = "";
    private IReadOnlyList<HabitBoardItem> _board = [];
    private IReadOnlyList<CategorySummary> _categories = [];

    public frm002_thoi_quen(AppServices services, frmMain shell) : base(services, shell, "Thói quen")
    {
        var add = new AppButton("Thói quen mới", ButtonKind.Primary, Icons.Add);
        add.Click += (_, _) => Shell.NewHabit();
        var categories = new AppButton("Danh mục", ButtonKind.Secondary, Icons.Folder);
        categories.Click += (_, _) => ManageCategories();
        Header.AddAction(add);
        Header.AddAction(categories);
    }

    public override void Reload()
    {
        if (!Guard.Run(() =>
            {
                _board = Services.Reports.Board(Session);
                _categories = Services.Categories.List(Session);
            }))
            return;
        var active = _board.Count(b => !b.Habit.IsArchived);
        Header.Subtitle = $"{active} thói quen đang dùng · {_board.Count(b => b.Schedules.Count > 0)} có lịch · {_board.Count(b => b.Today.Count > 0)} có việc hôm nay";
        Rebuild(Build);
    }

    private void Build()
    {
        // Thanh lọc: chip danh mục + ô tìm kiếm
        var bar = new Panel { Height = Theme.S(38), BackColor = Theme.Bg };
        var chips = new ChipBar { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        var chipItems = new List<(string, string, int?, Color?)> { ("all", "Tất cả", _board.Count(b => !b.Habit.IsArchived), null) };
        chipItems.AddRange(_categories.Select(c => ($"c{c.Category.Id}", c.Category.Name, (int?)_board.Count(b => b.Category.Id == c.Category.Id && !b.Habit.IsArchived),
            (Color?)Theme.ColorOf(c.Category.Color))));
        chipItems.Add(("archived", "Đã lưu trữ", _board.Count(b => b.Habit.IsArchived), null));
        chips.SetChips(chipItems);
        chips.Select(_chip);
        chips.SelectedChanged += (_, _) => { _chip = chips.SelectedKey; BeginInvoke(() => Rebuild(Build)); };
        var search = new TextField(null, "Tìm thói quen…") { Dock = DockStyle.Right, Width = Theme.S(260), Text = _search, BackColor = Theme.Bg };
        search.Height = Theme.S(38);
        search.Input.TextChanged += (_, _) =>
        {
            _search = search.Text;
            foreach (var card in Body.Controls.OfType<CardGrid>().SelectMany(g => g.Controls.OfType<HabitCard>()))
                card.Visible = Matches(card.Item);
            Body.Controls.OfType<CardGrid>().FirstOrDefault()?.PerformLayout();
        };
        bar.Controls.AddRange([chips, search]);
        Body.Add(bar);

        if (_categories.Count == 0)
        {
            var create = new AppButton("Tạo danh mục", ButtonKind.Primary, Icons.Add);
            create.Click += (_, _) => ManageCategories();
            Body.Add(Wrap(new EmptyState(Icons.Folder, "Bắt đầu bằng một danh mục",
                "Danh mục giúp nhóm thói quen theo lĩnh vực (Sức khỏe, Học tập…). Tạo danh mục trước, sau đó thêm thói quen.", create, height: 260)));
            return;
        }

        var items = _board.Where(b => _chip switch
        {
            "all" => !b.Habit.IsArchived,
            "archived" => b.Habit.IsArchived,
            _ => !b.Habit.IsArchived && $"c{b.Category.Id}" == _chip,
        }).ToList();
        if (items.Count == 0)
        {
            var add = new AppButton("Thói quen mới", ButtonKind.Primary, Icons.Add);
            add.Click += (_, _) => Shell.NewHabit();
            Body.Add(Wrap(_chip == "archived"
                ? new EmptyState(Icons.Archive, "Không có thói quen nào đã lưu trữ", "Thói quen lưu trữ được ẩn khỏi danh sách nhưng vẫn giữ toàn bộ lịch sử.", height: 200)
                : new EmptyState("🌱", "Chưa có thói quen nào", "Thêm thói quen đầu tiên, chọn biểu tượng và đặt lịch để bắt đầu theo dõi.", add, emoji: true, height: 250)));
            return;
        }
        var grid = Body.Add(new CardGrid(300));
        foreach (var item in items)
        {
            var card = new HabitCard(item) { Visible = Matches(item) };
            card.Open += (_, _) => ShowDetail(item);
            card.MenuClicked += (_, point) => ShowMenu(card, point);
            card.ToggleClicked += (_, _) => Toggle(card);
            card.ProgressClicked += (_, area) => ChooseProgress(card, area);
            grid.Controls.Add(card);
        }
    }

    private bool Matches(HabitBoardItem item) =>
        _search.Length == 0 || item.Habit.Name.Contains(_search.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static Control Wrap(Control content)
    {
        var card = new Card();
        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        card.Height = content.Height + card.Padding.Vertical;
        return card;
    }

    private void ShowDetail(HabitBoardItem item)
    {
        using var dialog = new dlg004_chi_tiet_thoi_quen(Services, Shell, item);
        dialog.ShowModal(Shell);
        Reload();
    }

    private void ShowMenu(HabitCard card, Point point)
    {
        var item = card.Item;
        var menu = MenuRenderer.Menu();
        // Thao tác chạy sau khi menu đóng hẳn (thẻ có thể bị dựng lại).
        void Later(Action action) => BeginInvoke(action);
        MenuRenderer.Item(menu, "Chỉnh sửa", () => Later(() => Edit(item.Habit.Id)), Icons.Edit);
        MenuRenderer.Item(menu, "Xem chi tiết & lịch sử", () => Later(() => ShowDetail(item)), Icons.History);
        menu.Items.Add(new ToolStripSeparator());
        MenuRenderer.Item(menu, item.Habit.IsArchived ? "Bỏ lưu trữ" : "Lưu trữ", () => Later(() => Archive(item)), Icons.Archive);
        MenuRenderer.Item(menu, "Xóa", () => Later(() => Delete(item)), Icons.Delete, danger: true);
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(card, point);
    }

    private void ChooseProgress(HabitCard card, Rectangle area)
    {
        if (card.EditableToday.Count == 1)
        {
            EditProgress(card, area, card.EditableToday[0]);
            return;
        }
        var menu = MenuRenderer.Menu();
        foreach (var record in card.EditableToday)
        {
            var label = $"{record.Occurrence.DueAt:HH:mm} · {record.PlanName} · {HabitCard.ProgressText(record)}";
            MenuRenderer.Item(menu, label, () => BeginInvoke(() => EditProgress(card, area, record)), Icons.Clock);
        }
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(card, menu);
        menu.Show(card, new Point(area.Left, area.Bottom));
    }

    private void Edit(int habitId)
    {
        using var dialog = new dlg001_thoi_quen(Services, Shell, habitId);
        if (dialog.ShowModal(Shell) == DialogResult.OK)
            Reload();
    }

    private void Archive(HabitBoardItem item)
    {
        var archive = !item.Habit.IsArchived;
        if (archive && item.Schedules.Count > 0 &&
            !ConfirmDialog.Ask(Shell, "Lưu trữ thói quen?", $"\"{item.Habit.Name}\" vẫn đang có lịch trong mục tiêu. Lưu trữ chỉ ẩn thói quen khỏi danh sách; lịch và lịch sử giữ nguyên.", "Lưu trữ"))
            return;
        if (Guard.Run(() => Services.Habits.SetArchived(Session, item.Habit.Id, archive), archive ? $"Đã lưu trữ \"{item.Habit.Name}\"" : $"Đã khôi phục \"{item.Habit.Name}\""))
            Reload();
    }

    private void Delete(HabitBoardItem item)
    {
        if (!ConfirmDialog.Ask(Shell, "Xóa thói quen?", $"Xóa \"{item.Habit.Name}\" vĩnh viễn? Chỉ xóa được thói quen chưa từng có lịch; nếu đã có lịch sử, hãy lưu trữ.", "Xóa", danger: true))
            return;
        if (Guard.Run(() => Services.Habits.Delete(Session, item.Habit.Id), $"Đã xóa \"{item.Habit.Name}\""))
            Reload();
    }

    /// <summary>Nút một chạm trên thẻ: đánh dấu lượt hôm nay (lượt chưa đạt đầu tiên) hoặc bỏ đánh dấu.</summary>
    private void Toggle(HabitCard card)
    {
        if (card.TodayTarget is not { } record)
            return;
        var o = record.Occurrence;
        var done = o.Status == OccurrenceStatus.Done;
        if (Guard.Run(() => Services.Journals.Record(Session, o.Id, done ? 0 : o.TargetSnapshot),
                done ? $"Đã bỏ đánh dấu \"{record.HabitName}\"" : $"Đã hoàn thành \"{record.HabitName}\"" + (o.DueAt > Now ? " trước giờ hẹn · +1 điểm" : "")))
            Reload();
    }

    private void ManageCategories()
    {
        using var dialog = new dlg002_danh_muc(Services, Shell);
        dialog.ShowModal(Shell);
        if (dialog.Changed)
            Reload();
    }
}
