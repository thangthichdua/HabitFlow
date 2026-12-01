using System.Drawing.Drawing2D;
using HabitFlow.BLL;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F1.1 – đăng nhập và tự đăng ký (quyết định D1). Bên trái là khối giới thiệu sản phẩm, bên phải là form;
/// chuyển qua lại giữa Đăng nhập / Tạo tài khoản ngay trong cùng cửa sổ.
/// </summary>
public sealed class frm000_dang_nhap : Form
{
    private readonly AppServices _services;
    private readonly Panel _form = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface };
    private readonly Stack _loginView = new() { BackColor = Theme.Surface, Gap = Theme.S(4) };
    private readonly Stack _registerView = new() { BackColor = Theme.Surface, Gap = Theme.S(4) };
    private readonly TextField _username = new("Tên đăng nhập", "vd. anna");
    private readonly TextField _password = new("Mật khẩu", password: true);
    private readonly CheckBox _remember = new()
    {
        Text = "Ghi nhớ đăng nhập trên máy này", Checked = true,
        Height = Theme.S(28), ForeColor = Theme.Text2, Font = Theme.Small, UseMnemonic = false,
    };
    private readonly Label _loginError = ErrorLabel();
    private readonly AppButton _loginButton = new("Đăng nhập", ButtonKind.Primary);
    private readonly TextField _newUsername = new("Tên đăng nhập", "vd. nguyen.an", "3–50 ký tự: chữ không dấu, số, dấu chấm, gạch dưới");
    private readonly TextField _fullName = new("Họ và tên", "vd. Nguyễn Thị An");
    private readonly TextField _newPassword = new("Mật khẩu", password: true, hint: $"Ít nhất {AuthService.MinPasswordLength} ký tự");
    private readonly TextField _confirm = new("Nhập lại mật khẩu", password: true);
    private readonly AppButton _registerButton = new("Tạo tài khoản", ButtonKind.Primary);
    private readonly Guard _registerGuard;

    public frm000_dang_nhap(AppServices services)
    {
        _services = services;
        Text = "HabitFlow – Đăng nhập";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Theme.S(980), Theme.S(620));
        BackColor = Theme.Surface;
        Font = Theme.Body;
        Icon = Brand.Icon;
        ForeColor = Theme.Text;
        _registerGuard = new Guard(_registerView).Field("Username", _newUsername).Field("FullName", _fullName)
            .Field("NewPassword", _newPassword).Field("Password", _newPassword).Field("ConfirmPassword", _confirm);

        var brand = new BrandPanel { Dock = DockStyle.Left, Width = Theme.S(430) };
        Controls.Add(_form);
        Controls.Add(brand);

        BuildLogin();
        BuildRegister();
        _form.Controls.AddRange([_loginView, _registerView]);
        _form.Resize += (_, _) => Center();
        _loginView.Resize += (_, _) => Center();
        _registerView.Resize += (_, _) => Center();
        ShowView(register: false);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.ClassIcon(Handle, Brand.Icon);
        Native.CaptionColor(Handle, Theme.Sidebar, Theme.Text);
    }

    public UserSession? Session { get; private set; }

    private static Label ErrorLabel() => new()
    {
        AutoSize = false, Height = Theme.S(40), ForeColor = Theme.Danger, Font = Theme.Small, BackColor = Theme.DangerSoft,
        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Theme.S(10), 0, Theme.S(10), 0), Visible = false, UseMnemonic = false,
    };

    private static Label Heading(string text) => new()
    {
        Text = text, Font = Theme.H1, ForeColor = Theme.Text, AutoSize = false, Height = Theme.S(40), UseMnemonic = false, BackColor = Theme.Surface,
    };

    private static Label Sub(string text) => new()
    {
        Text = text, Font = Theme.Body, ForeColor = Theme.Text2, AutoSize = false, Height = Theme.S(34), UseMnemonic = false, BackColor = Theme.Surface,
    };

    private static Control Switcher(string question, string action, Action onClick)
    {
        var row = new FlowLayoutPanel { Height = Theme.S(30), BackColor = Theme.Surface, WrapContents = false };
        var label = new Label { Text = question, AutoSize = true, ForeColor = Theme.Text2, Font = Theme.Body, Margin = new Padding(0, Theme.S(6), 0, 0), UseMnemonic = false };
        var link = new LinkText(action) { Margin = new Padding(0, Theme.S(6), 0, 0) };
        link.Click += (_, _) => onClick();
        row.Controls.AddRange([label, link]);
        return row;
    }

    private void BuildLogin()
    {
        _loginButton.AutoSize = false;
        _loginButton.Height = Theme.S(42);
        _loginButton.Click += async (_, _) => await LoginAsync();
        _loginView.Controls.AddRange([
            Heading("Chào mừng trở lại"),
            Sub("Đăng nhập để tiếp tục hành trình xây dựng thói quen."),
            new Panel { Height = Theme.S(8) },
            _username, _password, _remember, _loginError,
            new Panel { Height = Theme.S(4) },
            _loginButton,
            Switcher("Chưa có tài khoản? ", "Tạo tài khoản", () => ShowView(register: true)),
        ]);
    }

    private void BuildRegister()
    {
        _registerButton.AutoSize = false;
        _registerButton.Height = Theme.S(42);
        _registerButton.Click += async (_, _) =>
        {
            UserSession? session = null;
            var (user, name, password, confirm) = (_newUsername.Text, _fullName.Text, _newPassword.Text, _confirm.Text);
            if (await _registerGuard.RunAsync(_registerButton, () => session = _services.Auth.Register(user, name, password, confirm)))
            {
                Session = session;
                DialogResult = DialogResult.OK;
            }
        };
        _registerView.Controls.AddRange([
            Heading("Tạo tài khoản"),
            Sub("Miễn phí, chỉ mất một phút."),
            _fullName, _newUsername, _newPassword, _confirm,
            _registerButton,
            Switcher("Đã có tài khoản? ", "Đăng nhập", () => ShowView(register: false)),
        ]);
    }

    private void ShowView(bool register)
    {
        _loginView.Visible = !register;
        _registerView.Visible = register;
        AcceptButton = register ? _registerButton : _loginButton;
        Center();
        (register ? _fullName : _username).FocusInput();
    }

    private void Center()
    {
        var width = Math.Min(Theme.S(360), _form.ClientSize.Width - Theme.S(80));
        foreach (var view in new[] { _loginView, _registerView })
        {
            view.Width = width;
            view.Location = new Point((_form.ClientSize.Width - width) / 2, Math.Max(Theme.S(24), (_form.ClientSize.Height - view.Height) / 2));
        }
    }

    private async Task LoginAsync()
    {
        _loginError.Visible = false;
        UserSession? session = null;
        string? error = null;
        _loginButton.Busy = true;
        try
        {
            // Băm PBKDF2 mất ~0,1 giây: chạy nền để giao diện không đứng.
            var (user, password, remember) = (_username.Text, _password.Text, _remember.Checked);
            await Task.Run(() =>
            {
                try { session = _services.RememberedLogin.Login(user, password, remember); }
                catch (Domain.HabitFlowException ex) { error = ex.Message; }
            });
        }
        finally { _loginButton.Busy = false; }
        if (session != null)
        {
            Session = session;
            DialogResult = DialogResult.OK;
            return;
        }
        // Thông báo chung từ Service, không tiết lộ tên đăng nhập có tồn tại hay không.
        _loginError.Text = error;
        _loginError.Visible = true;
        _password.Input.SelectAll();
        _password.FocusInput();
        Center();
    }

    /// <summary>Khối giới thiệu: nền màu nhấn chuyển sắc, vòng tiến độ minh họa, ba điểm nổi bật.</summary>
    private sealed class BrandPanel : Panel
    {
        public BrandPanel() => SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            using (var bg = new LinearGradientBrush(ClientRectangle, Theme.Primary, Draw.Shade(Theme.Primary, -0.35), 55f))
                g.FillRectangle(bg, ClientRectangle);
            using (var soft = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
            {
                g.FillEllipse(soft, Width - Theme.S(170), -Theme.S(90), Theme.S(300), Theme.S(300));
                g.FillEllipse(soft, -Theme.S(120), Height - Theme.S(170), Theme.S(260), Theme.S(260));
            }
            var pad = Theme.S(44);
            var logo = new Rectangle(pad, Theme.S(44), Theme.S(40), Theme.S(40));
            Brand.Draw(g, logo);
            Draw.Text(g, "HabitFlow", Theme.H2, Color.White, new Rectangle(logo.Right + Theme.S(12), logo.Y, Theme.S(240), logo.Height));

            // Vòng minh họa
            var ring = new RectangleF(pad, Theme.S(128), Theme.S(120), Theme.S(120));
            using (var track = new Pen(Color.FromArgb(50, 255, 255, 255), Theme.S(12f)))
                g.DrawEllipse(track, ring);
            using (var arc = new Pen(Color.White, Theme.S(12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(arc, ring, -90, 270);
            Draw.Text(g, "75%", Theme.H1, Color.White, Rectangle.Round(ring), Draw.Center);
            Draw.Text(g, "🔥 21 ngày liên tiếp", Theme.BodyStrong, Color.White,
                new Rectangle((int)ring.Right + Theme.S(20), (int)ring.Y + Theme.S(34), Theme.S(220), Theme.S(22)));
            Draw.Text(g, "Mỗi ngày một chút, thành thói quen.", Theme.Small, Color.FromArgb(220, 255, 255, 255),
                new Rectangle((int)ring.Right + Theme.S(20), (int)ring.Y + Theme.S(58), Theme.S(220), Theme.S(36)), Draw.Wrap);

            Draw.Text(g, "Xây dựng thói quen tốt,\nđạt mục tiêu lớn.", Theme.H1, Color.White,
                new Rectangle(pad, Theme.S(290), Width - pad * 2, Theme.S(80)), Draw.Wrap);
            var y = Theme.S(390);
            foreach (var (glyph, text) in new[]
                     {
                         (Icons.Check, "Đánh dấu hoàn thành chỉ bằng một chạm"),
                         (Icons.Calendar, "Lịch tuần, tháng và nhắc trước giờ hẹn"),
                         (Icons.Stats, "Theo dõi chuỗi ngày và tỷ lệ hoàn thành"),
                     })
            {
                var bubble = new Rectangle(pad, y, Theme.S(30), Theme.S(30));
                Draw.Fill(g, bubble, Theme.S(9), Color.FromArgb(40, 255, 255, 255));
                Draw.Glyph(g, glyph, Theme.Icon(9.75f), Color.White, bubble);
                Draw.Text(g, text, Theme.Body, Color.White, new Rectangle(bubble.Right + Theme.S(12), y, Width - pad * 2 - Theme.S(42), bubble.Height));
                y += Theme.S(44);
            }
        }
    }
}
