using HabitFlow.BLL;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>
/// Shell: menu theo 5 nhánh BFD (F1–F5), vùng giữa chứa một form con, thanh trạng thái 3 ô
/// và F4.3 nhắc trước giờ thực hiện bằng thông báo khay hệ thống.
/// </summary>
public sealed class frmMain : Form
{
    private readonly AppServices _services;
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface };
    private readonly Dictionary<Type, ChildForm> _opened = [];
    private readonly ToolStripStatusLabel _user = StatusCell(false);
    private readonly ToolStripStatusLabel _date = StatusCell(false);
    private readonly ToolStripStatusLabel _upcoming = StatusCell(true);
    private readonly NotifyIcon _tray = new() { Icon = SystemIcons.Information, Text = "HabitFlow" };
    private readonly System.Windows.Forms.Timer _reminderTimer = new();
    private ChildForm? _current;

    public UserSession Session { get; private set; }
    public bool LoggedOut { get; private set; }

    public frmMain(AppServices services, UserSession session)
    {
        _services = services;
        Session = session;
        Text = "HabitFlow – Quản lý mục tiêu và thói quen cá nhân";
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1366, 768);
        MinimumSize = new Size(1100, 640);
        WindowState = FormWindowState.Maximized;

        var menu = new MenuStrip { BackColor = Theme.Panel, Font = Theme.Body, Padding = new Padding(8, 4, 0, 4), Renderer = new FlatRenderer() };
        var system = MenuOf("Hệ thống",
            session.IsAdmin ? Item("Quản lý tài khoản", () => Open(() => new frm006_ht_tai_khoan(_services, this))) : null,
            Item("Hồ sơ cá nhân", () => Open(() => new frm007_ht_ho_so(_services, this))),
            new ToolStripSeparator(),
            Item("Đăng xuất", Logout),
            Item("Thoát", Close));
        menu.Items.Add(system);
        if (!session.IsAdmin)
        {
            menu.Items.Add(MenuOf("Danh mục", Item("Danh mục && thói quen", () => Open(() => new frm001_dm_danh_muc_thoi_quen(_services, this)))));
            menu.Items.Add(MenuOf("Kế hoạch", Item("Lập kế hoạch", () => Open(() => new frm002_nv_lap_ke_hoach(_services, this)))));
            menu.Items.Add(MenuOf("Thực hiện",
                Item("Nhật ký ngày", OpenJournal),
                Item("Lịch biểu (tuần / tháng)", () => Open(() => new frm008_nv_lich_bieu(_services, this))),
                Item("Tra cứu lịch && lịch sử", () => Open(() => new frm004_nv_tra_cuu_lich(_services, this)))));
            menu.Items.Add(MenuOf("Báo cáo",
                Item("Hôm nay", () => OpenReport(0)),
                Item("Kế hoạch && thực hiện", () => OpenReport(1)),
                Item("Duy trì thói quen", () => OpenReport(2)),
                Item("Chưa hoàn thành", () => OpenReport(3))));
        }
        MainMenuStrip = menu;

        var status = new StatusStrip { BackColor = Theme.Panel, Font = Theme.Small, SizingGrip = false };
        status.Items.AddRange([_user, _date, _upcoming]);

        Controls.Add(_content);
        Controls.Add(menu);
        Controls.Add(status);

        _tray.BalloonTipClicked += (_, _) => { Activate(); OpenJournal(); };
        _reminderTimer.Interval = services.Settings.ReminderPollSeconds * 1000;
        _reminderTimer.Tick += (_, _) => Tick();
        FormClosed += (_, _) => { _reminderTimer.Stop(); _tray.Visible = false; _tray.Dispose(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateStatus();
        if (Session.IsAdmin)
            Open(() => new frm006_ht_tai_khoan(_services, this));
        else
        {
            OpenReport(0); // D1: dashboard "Hôm nay" hiện ngay sau khi đăng nhập.
            _tray.Visible = true;
            _reminderTimer.Start();
            Tick();
        }
    }

    public T Open<T>(Func<T> create) where T : ChildForm
    {
        if (!_opened.TryGetValue(typeof(T), out var form))
        {
            form = create();
            _opened[typeof(T)] = form;
            _content.Controls.Add(form);
        }
        if (_current != form)
        {
            _current?.Hide();
            _current = form;
        }
        form.Show();
        form.BringToFront();
        form.Reload();
        return (T)form;
    }

    public void OpenJournal() => Open(() => new frm003_nv_nhat_ky_ngay(_services, this));

    public void OpenReport(int tab) => Open(() => new frm005_bc_dashboard(_services, this)).SelectTab(tab);

    /// <summary>Sau khi sửa hồ sơ, Service trả phiên mới với họ tên mới.</summary>
    public void UpdateSession(UserSession session)
    {
        Session = session;
        UpdateStatus();
    }

    /// <summary>Gọi lại sau mỗi thao tác làm thay đổi lịch hoặc kết quả.</summary>
    public void UpdateStatus()
    {
        _user.Text = $"{Session.FullName} ({Session.Role})";
        var now = _services.Clock.Now;
        _date.Text = $"{Theme.WeekdayName(now.DayOfWeek)} {Theme.Date(now)}";
        if (Session.IsAdmin)
        {
            _upcoming.Text = "Quản lý tài khoản người dùng";
            return;
        }
        try
        {
            var next = _services.Reports.Today(Session).Upcoming.FirstOrDefault();
            _upcoming.Text = next is null ? "Hôm nay không còn lượt sắp đến hạn" : $"Sắp đến hạn: {next.HabitName} lúc {Theme.Time(next.Occurrence.DueAt)}";
        }
        catch (Domain.HabitFlowException ex)
        {
            _upcoming.Text = ex.Message;
        }
    }

    private void Tick()
    {
        try
        {
            var due = _services.Reminders.CollectDue(Session);
            foreach (var reminder in due)
                _tray.ShowBalloonTip(10000, "HabitFlow – sắp đến giờ",
                    $"{reminder.HabitName} lúc {Theme.Time(reminder.DueAt)} (còn {reminder.MinutesLeft} phút)", ToolTipIcon.Info);
            UpdateStatus();
        }
        catch (Domain.HabitFlowException)
        {
            // Nhắc là phụ: lỗi tạm thời (CSDL đang bận) thì thử lại ở nhịp sau, không làm phiền người dùng.
        }
    }

    private void Logout()
    {
        LoggedOut = true;
        Close();
    }

    private static ToolStripStatusLabel StatusCell(bool spring) => new()
    {
        Spring = spring, TextAlign = ContentAlignment.MiddleLeft, BorderSides = spring ? ToolStripStatusLabelBorderSides.None : ToolStripStatusLabelBorderSides.Right,
        BorderStyle = Border3DStyle.Flat, Padding = new Padding(8, 0, 8, 0),
    };

    private static ToolStripMenuItem MenuOf(string text, params ToolStripItem?[] items)
    {
        var menu = new ToolStripMenuItem(text);
        menu.DropDownItems.AddRange(items.OfType<ToolStripItem>().ToArray());
        return menu;
    }

    private static ToolStripMenuItem Item(string text, Action action) => new(text, null, (_, _) => action());

    private sealed class FlatRenderer() : ToolStripProfessionalRenderer(new FlatColors());

    private sealed class FlatColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.PrimarySelected;
        public override Color MenuItemSelectedGradientBegin => Theme.PrimarySelected;
        public override Color MenuItemSelectedGradientEnd => Theme.PrimarySelected;
        public override Color MenuItemPressedGradientBegin => Theme.PrimarySelected;
        public override Color MenuItemPressedGradientEnd => Theme.PrimarySelected;
        public override Color MenuItemBorder => Theme.Border;
        public override Color MenuBorder => Theme.Border;
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
    }
}
