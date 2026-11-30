using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Dialogs;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F3 – Mục tiêu (kế hoạch): thẻ tiến độ theo trạng thái (đang theo đuổi, nháp, hoàn tất, đã hủy), mở để soạn;
/// menu nhanh kích hoạt / hoàn tất / hủy theo máy trạng thái BR08.
/// </summary>
public sealed class frm003_muc_tieu : Page
{
    private string _tab = "active";
    private IReadOnlyList<GoalProgress> _goals = [];
    private Dictionary<int, (string Icon, Color Color)> _habitLook = [];

    public frm003_muc_tieu(AppServices services, frmMain shell) : base(services, shell, "Mục tiêu")
    {
        var add = new AppButton("Mục tiêu mới", ButtonKind.Primary, Icons.Add);
        add.Click += (_, _) => Open(null);
        Header.AddAction(add);
    }

    public override void Reload()
    {
        IReadOnlyList<HabitBoardItem> board = [];
        if (!Guard.Run(() =>
            {
                _goals = Services.Reports.Goals(Session);
                board = Services.Reports.Board(Session);
            }))
            return;
        _habitLook = board.ToDictionary(b => b.Habit.Id, b => (b.Habit.Icon, Theme.ColorOf(b.Category.Color)));
        var active = _goals.Count(g => g.Plan.Status == PlanStatus.Active);
        Header.Subtitle = active == 0 ? "Chưa có mục tiêu nào đang chạy" : $"{active} mục tiêu đang theo đuổi · {_goals.Count} mục tiêu tất cả";
        Rebuild(Build);
    }

    private static readonly (string Key, string Text, PlanStatus? Status)[] Tabs =
    [
        ("active", "Đang theo đuổi", PlanStatus.Active), ("draft", "Nháp", PlanStatus.Draft),
        ("completed", "Hoàn tất", PlanStatus.Completed), ("cancelled", "Đã hủy", PlanStatus.Cancelled), ("all", "Tất cả", null),
    ];

    private void Build()
    {
        var chips = new ChipBar { BackColor = Theme.Bg };
        chips.SetChips(Tabs.Select(t => (t.Key, t.Text, (int?)_goals.Count(g => t.Status is null || g.Plan.Status == t.Status), (Color?)null)));
        chips.Select(_tab);
        chips.SelectedChanged += (_, _) => { _tab = chips.SelectedKey; BeginInvoke(() => Rebuild(Build)); };
        Body.Add(chips);

        var status = Tabs.First(t => t.Key == _tab).Status;
        var goals = _goals.Where(g => status is null || g.Plan.Status == status)
            .OrderBy(g => g.Plan.Status).ThenByDescending(g => g.Plan.Priority).ThenBy(g => g.Plan.EndDate).ToList();
        if (goals.Count == 0)
        {
            var add = new AppButton("Tạo mục tiêu", ButtonKind.Primary, Icons.Add);
            add.Click += (_, _) => Open(null);
            var card = new Card();
            var empty = new EmptyState("🎯", _tab == "active" ? "Chưa có mục tiêu nào đang chạy" : "Không có mục tiêu nào ở mục này",
                "Mục tiêu gom các thói quen với một hạn chót cụ thể, ví dụ \"Chạy 5 km trước Tết\". Tạo nháp, đặt lịch rồi kích hoạt.",
                add, emoji: true, height: 250) { Dock = DockStyle.Fill };
            card.Controls.Add(empty);
            card.Height = empty.Height + card.Padding.Vertical;
            Body.Add(card);
            return;
        }
        var grid = Body.Add(new CardGrid(380));
        foreach (var goal in goals)
        {
            var card = new GoalCard(goal, _habitLook, Today);
            card.Open += (_, _) => Open(goal.Plan.Id);
            card.MenuClicked += (_, point) => ShowMenu(card, point);
            grid.Controls.Add(card);
        }
    }

    private void Open(int? planId)
    {
        using var dialog = new dlg003_muc_tieu(Services, Shell, planId);
        dialog.ShowModal(Shell);
        Reload();
    }

    private void ShowMenu(GoalCard card, Point point)
    {
        var plan = card.Goal.Plan;
        var menu = MenuRenderer.Menu();
        void Later(Action action) => BeginInvoke(action);
        MenuRenderer.Item(menu, plan.Status is PlanStatus.Draft or PlanStatus.Active ? "Mở & chỉnh sửa" : "Xem chi tiết", () => Later(() => Open(plan.Id)), Icons.Edit);
        if (plan.Status == PlanStatus.Draft)
            MenuRenderer.Item(menu, "Kích hoạt", () => Later(() => Change(plan, "activate")), Icons.Lightning);
        if (plan.Status == PlanStatus.Active)
            MenuRenderer.Item(menu, "Hoàn tất", () => Later(() => Change(plan, "complete")), Icons.Flag);
        if (plan.Status is PlanStatus.Draft or PlanStatus.Active)
        {
            menu.Items.Add(new ToolStripSeparator());
            MenuRenderer.Item(menu, "Hủy mục tiêu", () => Later(() => Change(plan, "cancel")), Icons.Close, danger: true);
        }
        menu.Closed += (_, _) => MenuRenderer.DisposeLater(this, menu);
        menu.Show(card, point);
    }

    private void Change(Plan plan, string action)
    {
        var (title, message, confirm, danger) = action switch
        {
            "activate" => ("Kích hoạt mục tiêu?", "Hệ thống sẽ sinh lịch thực hiện từ hôm nay. Sau khi kích hoạt, thời hạn không đổi được nữa.", "Kích hoạt", false),
            "complete" => ("Hoàn tất mục tiêu?", "Các lượt tương lai chưa ghi sẽ được xóa; lịch sử giữ nguyên.", "Hoàn tất", false),
            _ => ("Hủy mục tiêu?", "Các lượt tương lai chưa ghi sẽ bị xóa, lịch sử giữ nguyên. Thao tác này không hoàn tác được.", "Hủy mục tiêu", true),
        };
        if (!ConfirmDialog.Ask(Shell, title, $"\"{plan.Name}\": {message}", confirm, danger))
            return;
        var done = action switch { "activate" => "Đã kích hoạt", "complete" => "Đã hoàn tất", _ => "Đã hủy" };
        if (Guard.Run(() =>
            {
                switch (action)
                {
                    case "activate": Services.Plans.Activate(Session, plan.Id); break;
                    case "complete": Services.Plans.Complete(Session, plan.Id); break;
                    default: Services.Plans.Cancel(Session, plan.Id); break;
                }
            }, $"{done} \"{plan.Name}\""))
            Reload();
    }
}
