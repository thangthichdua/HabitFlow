using System.Media;
using HabitFlow.BLL;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Dialogs;
using HabitFlow.GUI.State;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// Cửa sổ chính: thanh điều hướng trái + vùng nội dung (một trang mỗi lần). Quản lý phiên đăng nhập,
/// tùy chọn người dùng, phím tắt (Ctrl+1…6, Ctrl+N) và nhắc trước giờ thực hiện (F4.3).
/// </summary>
public sealed class frmMain : Form
{
    private readonly AppServices _services;
    private readonly Sidebar _sidebar = new();
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    private readonly Dictionary<string, Page> _pages = [];
    private readonly NotifyIcon _tray = new() { Icon = Brand.Icon, Text = "HabitFlow" };
    private readonly System.Windows.Forms.Timer _reminders = new();
    private Page? _current;
    private string _settingsSection = "profile";

    public frmMain(AppServices services, UserSession session)
    {
        _services = services;
        Session = session;
        Prefs = UserPreferences.Load(services.Settings.DatabasePath, session.Username);
        Theme.UseAccent(Prefs.Accent);
        Theme.UseColorMode(Prefs.ColorMode);
        _sidebar.BackColor = Theme.Sidebar;
        _content.BackColor = Theme.Bg;
        ForeColor = Theme.Text;

        Text = "HabitFlow";
        Font = Theme.Body;
        BackColor = Theme.Bg;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(Theme.S(1440), Theme.S(900));
        MinimumSize = new Size(Theme.S(1180), Theme.S(700));
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;
        Icon = Brand.Icon;

        _sidebar.SetItems(session.IsAdmin
            ?
            [
                new Sidebar.Item("accounts", Icons.Users, "Tài khoản", "Ctrl+1"),
                new Sidebar.Item("settings", Icons.Settings, "Cài đặt", "Ctrl+2"),
            ]
            :
            [
                new Sidebar.Item("dashboard", Icons.Home, "Tổng quan", "Ctrl+1"),
                new Sidebar.Item("habits", Icons.Habits, "Thói quen", "Ctrl+2"),
                new Sidebar.Item("goals", Icons.Goals, "Mục tiêu", "Ctrl+3"),
                new Sidebar.Item("calendar", Icons.Calendar, "Lịch", "Ctrl+4"),
                new Sidebar.Item("stats", Icons.Stats, "Thống kê", "Ctrl+5"),
                new Sidebar.Item("settings", Icons.Settings, "Cài đặt", "Ctrl+6"),
            ]);
        _sidebar.ShowQuickAdd = !session.IsAdmin;
        _sidebar.SetUser(session.FullName, session.IsAdmin ? "Quản trị viên" : "Thành viên");
        _sidebar.Navigate += (_, key) => Navigate(key);
        _sidebar.QuickAdd += (_, _) => NewHabit();
        _sidebar.Logout += (_, _) => Logout();

        var divider = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border };
        Controls.Add(_content);
        Controls.Add(divider);
        Controls.Add(_sidebar);

        _tray.BalloonTipClicked += (_, _) => { Activate(); Navigate("dashboard"); };
        _reminders.Interval = services.Settings.ReminderPollSeconds * 1000;
        _reminders.Tick += (_, _) => CheckReminders();
        FormClosed += (_, _) =>
        {
            _reminders.Stop();
            _tray.Visible = false;
            _tray.Dispose();
        };
    }

    public UserSession Session { get; private set; }
    public UserPreferences Prefs { get; }
    public bool LoggedOut { get; private set; }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.ClassIcon(Handle, Brand.Icon);
        Native.CaptionColor(Handle, Theme.Sidebar, Theme.Text);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Navigate(Session.IsAdmin ? "accounts" : Prefs.StartPage == "calendar" ? "calendar" : "dashboard");
        ApplyReminderPreference();
    }

    public void Navigate(string key)
    {
        if (Session.IsAdmin && key is not ("accounts" or "settings"))
            key = "accounts";
        if (!_pages.TryGetValue(key, out var page))
        {
            page = key switch
            {
                "habits" => new frm002_thoi_quen(_services, this),
                "goals" => new frm003_muc_tieu(_services, this),
                "calendar" => new frm004_lich(_services, this),
                "stats" => new frm005_thong_ke(_services, this),
                "settings" => new frm006_cai_dat(_services, this, _settingsSection),
                "accounts" => new frm007_tai_khoan(_services, this),
                _ => new frm001_tong_quan(_services, this),
            };
            _pages[key] = page;
            _content.Controls.Add(page);
        }
        _sidebar.Select(key);
        if (_current != page)
        {
            _current?.Hide();
            _current = page;
        }
        page.Show();
        page.BringToFront();
        page.Reload();
    }

    /// <summary>Gọi sau mỗi thao tác làm thay đổi dữ liệu dùng chung: trang hiện tại nạp lại.</summary>
    public void RefreshCurrent() => _current?.Reload();

    public void NewHabit()
    {
        if (Session.IsAdmin)
            return;
        using var dialog = new dlg001_thoi_quen(_services, this, null);
        if (dialog.ShowModal(this) == DialogResult.OK)
            RefreshCurrent();
    }

    public void UpdateSession(UserSession session)
    {
        Session = session;
        _sidebar.SetUser(session.FullName, session.IsAdmin ? "Quản trị viên" : "Thành viên");
    }

    /// <summary>Đổi màu nhấn: dựng lại các trang để mọi thành phần lấy màu mới.</summary>
    public void ApplyAccent(string key)
    {
        Theme.UseAccent(key);
        var current = _sidebar.SelectedKey;
        if (_pages.GetValueOrDefault("settings") is frm006_cai_dat settings)
            _settingsSection = settings.Section;
        foreach (var page in _pages.Values)
            page.Dispose();
        _pages.Clear();
        _current = null;
        _sidebar.Invalidate();
        Navigate(current);
    }

    public void SavePrefs()
    {
        if (!Prefs.Save(_services.Settings.DatabasePath, Session.Username))
            Toast.Show(this, "Không lưu được tùy chọn (thư mục dữ liệu chỉ đọc). Thay đổi chỉ áp dụng trong phiên này.", ToastKind.Error);
    }

    public void ApplyReminderPreference()
    {
        var on = !Session.IsAdmin && Prefs.Reminders;
        _tray.Visible = on;
        if (on)
        {
            _reminders.Start();
            CheckReminders();
        }
        else
            _reminders.Stop();
    }

    private void CheckReminders()
    {
        try
        {
            var due = _services.Reminders.CollectDue(Session);
            foreach (var reminder in due)
            {
                var text = $"{reminder.HabitName} lúc {reminder.DueAt:HH:mm} (còn {reminder.MinutesLeft} phút)";
                _tray.ShowBalloonTip(10000, "Sắp đến giờ", text, ToolTipIcon.Info);
                if (ContainsFocus)
                    Toast.Show(this, "Sắp đến giờ: " + text, ToastKind.Info);
            }
            if (due.Count > 0 && Prefs.ReminderSound)
                SystemSounds.Asterisk.Play();
        }
        catch (Domain.HabitFlowException)
        {
            // Nhắc là phụ: CSDL tạm bận thì thử lại ở nhịp sau, không làm phiền người dùng.
        }
    }

    private void Logout()
    {
        if (!new Guard(this).Run(_services.RememberedLogin.Forget)) return;
        LoggedOut = true;
        Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var keys = Session.IsAdmin ? new[] { "accounts", "settings" } : ["dashboard", "habits", "goals", "calendar", "stats", "settings"];
        if ((keyData & Keys.Control) == Keys.Control)
        {
            var key = keyData & Keys.KeyCode;
            if (key >= Keys.D1 && key < Keys.D1 + keys.Length)
            {
                Navigate(keys[key - Keys.D1]);
                return true;
            }
            if (key == Keys.N && ActiveForm == this)
            {
                NewHabit();
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
