using HabitFlow.BLL;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>F1.1 – đăng nhập; liên kết "Tạo mới" mở form tự đăng ký (quyết định D1).</summary>
public sealed class frm000_dang_nhap : Form
{
    private readonly AppServices _services;
    private readonly TextBox _username = Theme.TextBox(300);
    private readonly TextBox _password = Theme.TextBox(300, password: true);
    private readonly Label _error = Theme.Hint("", Theme.Danger);
    private readonly Guard _guard;

    public UserSession? Session { get; private set; }

    public frm000_dang_nhap(AppServices services)
    {
        _services = services;
        _guard = new Guard(this).Field("Username", _username).Field("Password", _password);
        Text = "Đăng nhập HabitFlow";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Panel;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(400, 360);

        var login = Theme.PrimaryButton("Đăng nhập", (_, _) => DoLogin());
        login.Dock = DockStyle.Top;
        login.Margin = new Padding(0, 8, 0, 8);
        var register = new LinkLabel { Text = "Chưa có tài khoản? Tạo mới", AutoSize = true, LinkColor = Theme.Primary, Margin = new Padding(0, 8, 0, 0) };
        register.LinkClicked += (_, _) => Register();
        _error.MaximumSize = new Size(300, 0);

        var layout = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill, Padding = new Padding(40, 28, 40, 20),
        };
        var title = Theme.Heading("Đăng nhập HabitFlow");
        title.Margin = new Padding(0, 0, 0, 16);
        layout.Controls.AddRange([title, Theme.FieldLabel("Tên đăng nhập"), _username, Theme.FieldLabel("Mật khẩu"), _password, _error, login, register]);
        login.Width = 300;
        Controls.Add(new BorderedPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Controls = { layout } });
        AcceptButton = login;
    }

    private void DoLogin()
    {
        _error.Text = "";
        try
        {
            Session = _services.Auth.Login(_username.Text, _password.Text);
            DialogResult = DialogResult.OK;
        }
        catch (Domain.HabitFlowException ex)
        {
            // Thông báo chung từ Service, không tiết lộ tên đăng nhập có tồn tại hay không.
            _error.Text = ex.Message;
            _password.SelectAll();
            _password.Focus();
        }
    }

    private void Register()
    {
        using var form = new frm000_tao_tai_khoan(_services);
        if (form.ShowDialog(this) == DialogResult.OK && form.Session != null)
        {
            Session = form.Session;
            DialogResult = DialogResult.OK;
        }
    }
}

/// <summary>Người dùng tự đăng ký tài khoản Member.</summary>
public sealed class frm000_tao_tai_khoan : Form
{
    private readonly TextBox _username = Theme.TextBox(320);
    private readonly TextBox _fullName = Theme.TextBox(320);
    private readonly TextBox _password = Theme.TextBox(320, password: true);
    private readonly TextBox _confirm = Theme.TextBox(320, password: true);

    public UserSession? Session { get; private set; }

    public frm000_tao_tai_khoan(AppServices services)
    {
        var guard = new Guard(this).Field("Username", _username).Field("FullName", _fullName)
            .Field("Password", _password).Field("NewPassword", _password).Field("ConfirmPassword", _confirm);
        Text = "Tạo tài khoản";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 440);

        var create = Theme.PrimaryButton("Tạo tài khoản", (_, _) =>
        {
            if (guard.Run(() => Session = services.Auth.Register(_username.Text, _fullName.Text, _password.Text, _confirm.Text)))
                DialogResult = DialogResult.OK;
        });
        var cancel = Theme.SecondaryButton("Hủy", (_, _) => DialogResult = DialogResult.Cancel);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Width = 320, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.AddRange([create, cancel]);

        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill, Padding = new Padding(40, 24, 40, 16) };
        layout.Controls.AddRange([
            Theme.Heading("Tạo tài khoản"),
            Theme.FieldLabel("Tên đăng nhập"), _username,
            Theme.Hint("3–50 ký tự: chữ không dấu, chữ số, dấu chấm hoặc gạch dưới"),
            Theme.FieldLabel("Họ tên"), _fullName,
            Theme.FieldLabel("Mật khẩu"), _password, Theme.Hint($"Ít nhất {AuthService.MinPasswordLength} ký tự"),
            Theme.FieldLabel("Nhập lại mật khẩu"), _confirm,
            buttons,
        ]);
        Controls.Add(layout);
        AcceptButton = create;
        CancelButton = cancel;
    }
}
