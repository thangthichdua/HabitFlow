using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Dialogs;

namespace HabitFlow.GUI.Pages;

/// <summary>F1.2 / UC08 – Admin quản trị tài khoản; không xem được dữ liệu thói quen và nhật ký của người dùng (BR10).</summary>
public sealed class frm007_tai_khoan : Page
{
    private readonly AppButton _lock = new("Khóa / Mở khóa", ButtonKind.Secondary, Icons.Lock);
    private readonly AppButton _reset = new("Đặt lại mật khẩu", ButtonKind.Secondary, Icons.Key);
    private IReadOnlyList<User> _users = [];
    private DataGridView? _table;

    public frm007_tai_khoan(AppServices services, frmMain shell) : base(services, shell, "Tài khoản người dùng")
    {
        var add = new AppButton("Thêm tài khoản", ButtonKind.Primary, Icons.Add);
        add.Click += (_, _) =>
        {
            using var dialog = new dlg006_tai_khoan(Services, Shell);
            if (dialog.ShowModal(Shell) == DialogResult.OK)
                Reload();
        };
        _lock.Click += (_, _) => ToggleLock();
        _reset.Click += (_, _) => ResetPassword();
        Header.AddAction(add);
        Header.AddAction(_reset);
        Header.AddAction(_lock);
    }

    private User? Selected => _table?.CurrentRow?.Tag is int id ? _users.FirstOrDefault(u => u.Id == id) : null;

    public override void Reload()
    {
        var keep = Selected?.Id;
        if (!Guard.Run(() => _users = Services.Accounts.List(Session)))
            return;
        Header.Subtitle = $"{_users.Count} tài khoản · {_users.Count(u => u.IsLocked)} đang khóa";
        Header.Invalidate();
        Rebuild(() =>
        {
            Body.Add(new Banner("Quản trị viên chỉ quản lý tài khoản, không xem được thói quen, mục tiêu và nhật ký của người dùng (BR10)."));
            var card = Body.Add(new SectionCard("Danh sách tài khoản", "Chọn một dòng rồi dùng các nút phía trên.", 18));
            var table = Table.Create();
            table.Column("User", "Tên đăng nhập", 120);
            table.Column("Name", "Họ tên", 180);
            table.Column("Role", "Vai trò", 110);
            table.Column("State", "Trạng thái", 110, pill: true);
            table.Column("Failed", "Đăng nhập sai", 90, numeric: true);
            table.Column("Created", "Ngày tạo", 100, numeric: true);
            foreach (var user in _users)
            {
                var i = table.Rows.Add(user.Username, user.FullName, user.IsAdmin ? "Quản trị viên" : "Thành viên", user.IsLocked ? "Đã khóa" : "Hoạt động",
                    user.FailedLoginCount, user.CreatedAt.ToString("dd/MM/yyyy"));
                table.Rows[i].Tag = user.Id;
                if (user.Id == keep)
                    table.CurrentCell = table.Rows[i].Cells[0];
            }
            Table.FitRows(table, 3, 16);
            table.SelectionChanged += (_, _) => UpdateButtons();
            _table = table;
            card.Body.Add(table);
        });
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var user = Selected;
        _lock.Enabled = _reset.Enabled = user != null;
        _lock.Text = user?.IsLocked == true ? "Mở khóa" : "Khóa";
        Header.PerformLayout();
        _lock.Invalidate();
    }

    private void ToggleLock()
    {
        if (Selected is not { } user)
            return;
        var unlock = user.IsLocked;
        if (!ConfirmDialog.Ask(Shell, unlock ? "Mở khóa tài khoản?" : "Khóa tài khoản?",
                unlock ? $"\"{user.Username}\" sẽ đăng nhập lại được." : $"\"{user.Username}\" sẽ không đăng nhập được cho đến khi được mở khóa.",
                unlock ? "Mở khóa" : "Khóa", danger: !unlock))
            return;
        if (Guard.Run(() => Services.Accounts.SetLocked(Session, user.Id, !unlock), unlock ? $"Đã mở khóa \"{user.Username}\"" : $"Đã khóa \"{user.Username}\""))
            Reload();
    }

    private void ResetPassword()
    {
        if (Selected is not { } user || PromptDialog.Ask(Shell, "Đặt lại mật khẩu", $"Mật khẩu mới cho \"{user.Username}\" (ít nhất 6 ký tự)", password: true) is not { } password)
            return;
        if (Guard.Run(() => Services.Accounts.ResetPassword(Session, user.Id, password), $"Đã đặt lại mật khẩu và mở khóa \"{user.Username}\""))
            Reload();
    }
}
