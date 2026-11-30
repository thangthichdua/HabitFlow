using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F1.3 – hồ sơ cá nhân và đổi mật khẩu.</summary>
public sealed class frm007_ht_ho_so : ChildForm
{
    private readonly TextBox _username = Theme.TextBox(320);
    private readonly TextBox _fullName = Theme.TextBox(320);
    private readonly TextBox _current = Theme.TextBox(320, password: true);
    private readonly TextBox _new = Theme.TextBox(320, password: true);
    private readonly TextBox _confirm = Theme.TextBox(320, password: true);

    public frm007_ht_ho_so(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("FullName", _fullName).Field("CurrentPassword", _current).Field("NewPassword", _new).Field("ConfirmPassword", _confirm);
        _username.ReadOnly = true;
        _username.BackColor = Theme.PanelAlt;

        var profile = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top };
        profile.Controls.AddRange([Theme.FieldLabel("Tên đăng nhập"), _username, Theme.FieldLabel("Họ tên"), _fullName,
            Theme.PrimaryButton("Lưu hồ sơ", (_, _) => SaveProfile()).Also(b => b.Margin = new Padding(0, 12, 0, 0))]);

        var password = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top };
        password.Controls.AddRange([Theme.SectionTitle("Đổi mật khẩu"), Theme.FieldLabel("Mật khẩu hiện tại"), _current,
            Theme.FieldLabel("Mật khẩu mới"), _new, Theme.Hint($"Ít nhất {BLL.AuthService.MinPasswordLength} ký tự"),
            Theme.FieldLabel("Nhập lại mật khẩu mới"), _confirm,
            Theme.PrimaryButton("Đổi mật khẩu", (_, _) => ChangePassword()).Also(b => b.Margin = new Padding(0, 12, 0, 0))]);

        var column = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Left };
        column.Controls.Add(Card(profile));
        column.Controls.Add(Card(password));

        Controls.Add(column);
        Controls.Add(Theme.Heading("Hồ sơ cá nhân").Also(l => l.Dock = DockStyle.Top));
    }

    private static Control Card(Control content)
    {
        var card = new BorderedPanel { BackColor = Theme.Panel, Padding = new Padding(16, 10, 16, 14), AutoSize = true, Width = 380, Margin = new Padding(0, 0, 0, 16) };
        card.Controls.Add(content);
        return card;
    }

    public override void Reload()
    {
        _username.Text = Session.Username;
        _fullName.Text = Session.FullName;
        _current.Text = _new.Text = _confirm.Text = "";
    }

    private void SaveProfile()
    {
        BLL.UserSession updated = null!;
        if (Guard.Run(() => updated = Services.Auth.UpdateProfile(Session, _fullName.Text), "Đã lưu hồ sơ."))
            Shell.UpdateSession(updated);
    }

    private void ChangePassword()
    {
        if (Guard.Run(() => Services.Auth.ChangePassword(Session, _current.Text, _new.Text, _confirm.Text), "Đã đổi mật khẩu."))
            _current.Text = _new.Text = _confirm.Text = "";
    }
}
