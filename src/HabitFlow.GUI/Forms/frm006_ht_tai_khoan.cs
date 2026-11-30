using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F1.2 / UC08 – Admin quản trị tài khoản; không xem được dữ liệu thói quen và nhật ký (BR10).</summary>
public sealed class frm006_ht_tai_khoan : ChildForm
{
    private readonly DataGridView _grid = Theme.Grid();
    private IReadOnlyList<User> _users = [];

    public frm006_ht_tai_khoan(AppServices services, frmMain shell) : base(services, shell)
    {
        _grid.Column("Username", "Tên đăng nhập", 100);
        _grid.Column("FullName", "Họ tên", 160);
        _grid.Column("Role", "Vai trò", 70);
        _grid.Column("State", "Trạng thái", 80);
        _grid.Column("Created", "Ngày tạo", 80, numeric: true);

        var toolbar = Theme.Row(
            Theme.PrimaryButton("Thêm tài khoản", (_, _) => AddUser()),
            Theme.SecondaryButton("Khóa / Mở khóa", (_, _) => ToggleLock()),
            Theme.SecondaryButton("Đặt lại mật khẩu", (_, _) => ResetPassword()));
        var note = Theme.Hint("Quản trị viên không xem được dữ liệu thói quen và nhật ký của người dùng.");
        note.Dock = DockStyle.Bottom;

        Controls.Add(_grid);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        Controls.Add(toolbar);
        Controls.Add(note);
        Controls.Add(Theme.Heading("Quản lý tài khoản").Also(l => l.Dock = DockStyle.Top));
    }

    private User? Selected => _grid.CurrentRow?.Tag is int id ? _users.FirstOrDefault(u => u.Id == id) : null;

    public override void Reload()
    {
        var keep = Selected?.Id;
        if (!Guard.Run(() => _users = Services.Accounts.List(Session)))
            return;
        _grid.Rows.Clear();
        foreach (var user in _users)
        {
            var index = _grid.Rows.Add(user.Username, user.FullName, user.Role, user.IsLocked ? "Đã khóa" : "Hoạt động", Theme.Date(user.CreatedAt));
            var row = _grid.Rows[index];
            row.Tag = user.Id;
            row.Cells["State"].Style.ForeColor = user.IsLocked ? Theme.Danger : Theme.Success;
            if (user.Id == keep)
                _grid.CurrentCell = row.Cells[0];
        }
    }

    private void AddUser()
    {
        using var form = new AccountDialog(Services, Session);
        if (form.ShowDialog(this) == DialogResult.OK)
            Reload();
    }

    private void ToggleLock()
    {
        if (Selected is not { } user)
            return;
        var action = user.IsLocked ? "Mở khóa" : "Khóa";
        if (Guard.Confirm($"{action} tài khoản \"{user.Username}\"?") &&
            Guard.Run(() => Services.Accounts.SetLocked(Session, user.Id, !user.IsLocked), $"Đã {action.ToLowerInvariant()} tài khoản."))
            Reload();
    }

    private void ResetPassword()
    {
        if (Selected is not { } user || Prompt.Ask(this, "Đặt lại mật khẩu", $"Mật khẩu mới cho \"{user.Username}\"", password: true) is not { } password)
            return;
        Guard.Run(() => Services.Accounts.ResetPassword(Session, user.Id, password), "Đã đặt lại mật khẩu và mở khóa tài khoản.");
    }

    private sealed class AccountDialog : Form
    {
        public AccountDialog(AppServices services, UserSession session)
        {
            var username = Theme.TextBox(300);
            var fullName = Theme.TextBox(300);
            var role = Theme.Combo(140);
            role.Items.AddRange([UserRole.Member, UserRole.Admin]);
            role.SelectedIndex = 0;
            var password = Theme.TextBox(300, password: true);
            var guard = new Guard(this).Field("Username", username).Field("FullName", fullName).Field("NewPassword", password).Field("Password", password);
            Text = "Thêm tài khoản";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false;
            BackColor = Theme.Surface;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 360);
            var save = Theme.PrimaryButton("Tạo tài khoản", (_, _) =>
            {
                if (guard.Run(() => services.Accounts.Create(session, username.Text, fullName.Text, (UserRole)role.SelectedItem!, password.Text)))
                    DialogResult = DialogResult.OK;
            });
            var cancel = Theme.SecondaryButton("Hủy", (_, _) => DialogResult = DialogResult.Cancel);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Width = 300, Margin = new Padding(0, 12, 0, 0) };
            buttons.Controls.AddRange([save, cancel]);
            var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill, Padding = new Padding(30, 16, 30, 12) };
            layout.Controls.AddRange([Theme.FieldLabel("Tên đăng nhập"), username, Theme.FieldLabel("Họ tên"), fullName, Theme.FieldLabel("Vai trò"), role,
                Theme.FieldLabel("Mật khẩu"), password, Theme.Hint($"Ít nhất {AuthService.MinPasswordLength} ký tự"), buttons]);
            Controls.Add(layout);
            AcceptButton = save;
            CancelButton = cancel;
        }
    }
}
