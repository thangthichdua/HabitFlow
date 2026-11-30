using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using HabitFlow.BLL;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// F1.3 – Cài đặt: hồ sơ cá nhân, đổi mật khẩu, giao diện (màu nhấn, trang mở đầu), thông báo nhắc nhở, thông tin dữ liệu.
/// Mọi tùy chọn đều có tác dụng thật và được lưu theo từng tài khoản.
/// </summary>
public sealed class frm006_cai_dat : Page
{
    private string _section;
    internal string Section => _section;

    public frm006_cai_dat(AppServices services, frmMain shell, string section = "profile") : base(services, shell, "Cài đặt", "Tài khoản, giao diện và thông báo của bạn")
    {
        _section = section;
    }

    private (string Key, string Glyph, string Text)[] Sections => Session.IsAdmin
        ? [("profile", Icons.Person, "Hồ sơ"), ("security", Icons.Lock, "Bảo mật"), ("appearance", Icons.Palette, "Giao diện"), ("data", Icons.Database, "Dữ liệu & ứng dụng")]
        : [("profile", Icons.Person, "Hồ sơ"), ("security", Icons.Lock, "Bảo mật"), ("appearance", Icons.Palette, "Giao diện"),
            ("notifications", Icons.Bell, "Thông báo"), ("data", Icons.Database, "Dữ liệu & ứng dụng")];

    public override void Reload() => Rebuild(Build);

    private void Build()
    {
        var columns = Body.Add(new Columns(24, 76));
        var nav = columns.Parts[0];
        nav.Gap = Theme.S(4);
        foreach (var (key, glyph, text) in Sections)
        {
            var button = new AppButton(text, key == _section ? ButtonKind.Soft : ButtonKind.Ghost, glyph) { AutoSize = false, Height = Theme.S(40), TextAlign = ContentAlignment.MiddleLeft };
            button.Click += (_, _) => { _section = key; BeginInvoke(Reload); };
            nav.Add(new NavItem(button));
        }
        var content = columns.Parts[1];
        switch (_section)
        {
            case "security": content.Add(Security()); break;
            case "appearance": content.Add(Appearance()); break;
            case "notifications": content.Add(Notifications()); break;
            case "data": content.Add(Data()); break;
            default: content.Add(Profile()); break;
        }
    }

    /// <summary>Nút điều hướng phụ căn trái (bọc AppButton để giữ kiểu dáng nhưng đặt chữ sát trái).</summary>
    private sealed class NavItem : Panel
    {
        public NavItem(AppButton button)
        {
            Height = Theme.S(40);
            BackColor = Theme.Bg;
            button.Dock = DockStyle.Fill;
            Controls.Add(button);
        }
    }

    private Control Profile()
    {
        var card = new SectionCard("Hồ sơ cá nhân", "Tên hiển thị trên lời chào và thanh bên.", 24);
        var avatar = new Avatar(Session.FullName);
        var name = new TextField("Họ và tên");
        var username = new TextField("Tên đăng nhập") { ReadOnly = true };
        var role = new TextField("Vai trò") { ReadOnly = true };
        name.Text = Session.FullName;
        username.Text = Session.Username;
        role.Text = Session.IsAdmin ? "Quản trị viên (Admin)" : "Thành viên (Member)";
        var guard = new Guard(this).Field("FullName", name);
        var save = new AppButton("Lưu hồ sơ", ButtonKind.Primary, Icons.Check);
        save.Click += (_, _) =>
        {
            UserSession updated = null!;
            if (guard.Run(() => updated = Services.Auth.UpdateProfile(Session, name.Text), "Đã lưu hồ sơ"))
            {
                Shell.UpdateSession(updated);
                avatar.SetName(updated.FullName);
            }
        };
        card.Body.Add(avatar);
        card.Body.Add(name);
        card.Body.Add(new HRow(1, 1).Add(username, role));
        card.Body.Add(ButtonRow(save));
        return card;
    }

    private Control Security()
    {
        var card = new SectionCard("Đổi mật khẩu", $"Mật khẩu được lưu dạng băm PBKDF2; tối thiểu {AuthService.MinPasswordLength} ký tự.", 24);
        var current = new TextField("Mật khẩu hiện tại", password: true);
        var next = new TextField("Mật khẩu mới", password: true, hint: $"Ít nhất {AuthService.MinPasswordLength} ký tự");
        var confirm = new TextField("Nhập lại mật khẩu mới", password: true);
        var guard = new Guard(this).Field("CurrentPassword", current).Field("NewPassword", next).Field("ConfirmPassword", confirm);
        var save = new AppButton("Đổi mật khẩu", ButtonKind.Primary, Icons.Key);
        save.Click += (_, _) =>
        {
            if (guard.Run(() => Services.Auth.ChangePassword(Session, current.Text, next.Text, confirm.Text), "Đã đổi mật khẩu"))
                current.Text = next.Text = confirm.Text = "";
        };
        card.Body.Add(current);
        card.Body.Add(new HRow(1, 1).Add(next, confirm));
        card.Body.Add(ButtonRow(save));
        return card;
    }

    private Control Appearance()
    {
        var card = new SectionCard("Giao diện", "Thay đổi áp dụng ngay và được ghi nhớ cho tài khoản này.", 24);
        card.Body.Add(new SectionLabel("CHẾ ĐỘ GIAO DIỆN"));
        var mode = new Segmented("Theo hệ thống", "Sáng", "Tối")
        {
            SelectedIndex = Shell.Prefs.ColorMode switch { "light" => 1, "dark" => 2, _ => 0 }
        };
        mode.SelectedIndexChanged += (_, _) =>
        {
            Shell.Prefs.ColorMode = mode.SelectedIndex switch { 1 => "light", 2 => "dark", _ => "system" };
            Theme.UseColorMode(Shell.Prefs.ColorMode);
            Shell.SavePrefs();
        };
        var modes = new Panel { Height = mode.Height, BackColor = Theme.Surface };
        modes.Controls.Add(mode);
        card.Body.Add(modes);
        card.Body.Add(new SectionLabel("MÀU NHẤN"));
        var accents = new AccentPicker(Shell.Prefs.Accent);
        accents.Changed += (_, key) =>
        {
            Shell.Prefs.Accent = key;
            Shell.SavePrefs();
            BeginInvoke(() =>
            {
                Shell.ApplyAccent(key);
                Toast.Show(Shell, $"Đã đổi màu nhấn sang {Theme.Accent.Name.ToLowerInvariant()}");
            });
        };
        card.Body.Add(accents);
        if (!Session.IsAdmin)
        {
            card.Body.Add(new SectionLabel("TRANG MỞ ĐẦU SAU KHI ĐĂNG NHẬP"));
            var start = new Segmented("Tổng quan", "Lịch") { SelectedIndex = Shell.Prefs.StartPage == "calendar" ? 1 : 0 };
            start.SelectedIndexChanged += (_, _) =>
            {
                Shell.Prefs.StartPage = start.SelectedIndex == 1 ? "calendar" : "dashboard";
                Shell.SavePrefs();
                Toast.Show(Shell, $"Lần đăng nhập sau sẽ mở trang {(start.SelectedIndex == 1 ? "Lịch" : "Tổng quan")}");
            };
            var holder = new Panel { Height = start.Height, BackColor = Theme.Surface };
            holder.Controls.Add(start);
            card.Body.Add(holder);
        }
        return card;
    }

    private Control Notifications()
    {
        var prefs = Shell.Prefs;
        var card = new SectionCard("Thông báo nhắc nhở", "Nhắc trước giờ thực hiện qua thông báo của Windows và trong ứng dụng (F4.3).", 24);
        card.Body.Add(Toggle("Nhắc trước giờ thực hiện", "Bật để nhận thông báo cho các lượt có đặt \"nhắc trước\".", prefs.Reminders, on =>
        {
            prefs.Reminders = on;
            Shell.SavePrefs();
            Shell.ApplyReminderPreference();
            Toast.Show(Shell, on ? "Đã bật nhắc nhở" : "Đã tắt nhắc nhở");
        }));
        card.Body.Add(Toggle("Âm thanh khi nhắc", "Phát âm báo của hệ thống khi có lời nhắc.", prefs.ReminderSound, on =>
        {
            prefs.ReminderSound = on;
            Shell.SavePrefs();
            if (on) System.Media.SystemSounds.Asterisk.Play();
        }));
        var minutes = new NumberField("Nhắc mặc định trước (phút)", "Dùng làm giá trị gợi ý khi đặt lịch cho thói quen mới") { Width = Theme.S(260) };
        minutes.Value = prefs.DefaultReminderMinutes;
        var save = new AppButton("Lưu", ButtonKind.Secondary);
        save.Click += (_, _) =>
        {
            if (!minutes.TryRead(out var value, "Số phút"))
                return;
            if (value is < 0 or > 1440)
            {
                minutes.Error = "Trong khoảng 0–1440 phút.";
                return;
            }
            prefs.DefaultReminderMinutes = (int)value;
            Shell.SavePrefs();
            Toast.Show(Shell, $"Nhắc mặc định: trước {(int)value} phút");
        };
        card.Body.Add(new HRow(1, 1).Add(minutes, new Panel { BackColor = Theme.Surface, Height = 1 }));
        card.Body.Add(ButtonRow(save));
        return card;
    }

    private Control Data()
    {
        var settings = Services.Settings;
        var card = new SectionCard("Dữ liệu & ứng dụng", "Dữ liệu lưu cục bộ trong một tệp SQLite trên máy này.", 24);
        var path = new TextField("Tệp cơ sở dữ liệu") { ReadOnly = true };
        path.Text = settings.DatabasePath;
        var poll = new TextField("Chu kỳ kiểm tra nhắc nhở") { ReadOnly = true };
        poll.Text = $"{settings.ReminderPollSeconds} giây (đổi trong appsettings.json)";
        var version = new TextField("Phiên bản") { ReadOnly = true };
        version.Text = $"HabitFlow {typeof(Program).Assembly.GetName().Version?.ToString(3)} · lược đồ CSDL v{DAL.SqliteDatabase.SchemaVersion}";
        var open = new AppButton("Mở thư mục dữ liệu", ButtonKind.Secondary, Icons.Folder);
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{settings.DatabasePath}\"") { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Guard.Fail("Không mở được thư mục: " + ex.Message); }
        };
        card.Body.Add(path);
        card.Body.Add(new HRow(1, 1).Add(poll, version));
        card.Body.Add(ButtonRow(open));
        return card;
    }

    private static Control ButtonRow(params Control[] buttons)
    {
        var row = new FlowLayoutPanel { Height = Theme.S(44), BackColor = Theme.Surface, WrapContents = false, Padding = new Padding(0, Theme.S(6), 0, 0) };
        foreach (var b in buttons)
            b.Margin = new Padding(0, 0, Theme.S(10), 0);
        row.Controls.AddRange(buttons);
        return row;
    }

    private static Control Toggle(string title, string hint, bool value, Action<bool> changed)
    {
        var row = new Panel { Height = Theme.S(56), BackColor = Theme.Surface };
        var sw = new Switch();
        sw.SetSilently(value);
        sw.CheckedChanged += (_, _) => changed(sw.Checked);
        var label = new Label { Text = title, Font = Theme.BodyStrong, ForeColor = Theme.Text, AutoSize = true, BackColor = Theme.Surface, UseMnemonic = false, Location = new Point(Theme.S(56), Theme.S(6)) };
        var sub = new Label { Text = hint, Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, BackColor = Theme.Surface, UseMnemonic = false, Location = new Point(Theme.S(56), Theme.S(28)) };
        sw.Location = new Point(0, Theme.S(14));
        row.Controls.AddRange([sw, label, sub]);
        return row;
    }

    /// <summary>Ảnh đại diện chữ cái đầu + tên.</summary>
    private sealed class Avatar : PaintedControl
    {
        private string _name;

        public Avatar(string name)
        {
            _name = name;
            Height = Theme.S(72);
        }

        public void SetName(string name)
        {
            _name = name;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            var circle = new Rectangle(0, Theme.S(4), Theme.S(64), Theme.S(64));
            using (var brush = new SolidBrush(Draw.Tint(Theme.Primary, 0.8)))
                g.FillEllipse(brush, circle);
            Draw.Text(g, Draw.Initials(_name), Theme.H2, Theme.OnPrimarySoft, circle, Draw.Center);
            Draw.Text(g, _name, Theme.Title, Theme.Text, new Rectangle(circle.Right + Theme.S(16), Theme.S(14), Width - circle.Right, Theme.S(24)));
            Draw.Text(g, "Ảnh đại diện tạo từ chữ cái đầu của họ tên", Theme.Small, Theme.Muted,
                new Rectangle(circle.Right + Theme.S(16), Theme.S(38), Width - circle.Right, Theme.S(20)));
        }
    }

    /// <summary>Chọn màu nhấn: ô màu kèm tên, viền khi đang chọn.</summary>
    private sealed class AccentPicker : PaintedControl
    {
        private readonly int[] _widths = Theme.Accents.Select(a => Theme.S(64) +
            Math.Max(Draw.Measure(a.Name, Theme.Body).Width, Draw.Measure(a.Name, Theme.BodyStrong).Width)).ToArray();
        private readonly Rectangle[] _boxes = new Rectangle[Theme.Accents.Length];
        private string _value;
        private int _hover = -1;

        public AccentPicker(string value)
        {
            _value = value;
            ArrangeChips();
            Cursor = Cursors.Hand;
        }

        public event EventHandler<string>? Changed;

        private void ArrangeChips()
        {
            int gap = Theme.S(10);
            int columns = _widths.Length;
            if (_widths.Sum() + gap * (columns - 1) > Width)
                columns = Width >= 2 * _widths.Max() + gap ? 2 : 1;

            var widths = new int[columns];
            for (int i = 0; i < _widths.Length; i++)
                widths[i % columns] = Math.Max(widths[i % columns], _widths[i]);

            int extra = Math.Max(0, (Width - widths.Sum() - gap * (columns - 1)) / columns);
            int x = 0;
            for (int i = 0; i < _boxes.Length; i++)
            {
                if (i % columns == 0) x = 0;
                int width = Math.Min(Width, Math.Min(_widths.Max(), widths[i % columns] + extra));
                _boxes[i] = new Rectangle(x, Theme.S(2) + i / columns * Theme.S(66), width, Theme.S(58));
                x += width + gap;
            }
            Height = _boxes[^1].Bottom + Theme.S(6);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            if (_widths != null && _boxes != null) ArrangeChips();
            base.OnSizeChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            for (var i = 0; i < Theme.Accents.Length; i++)
            {
                var accent = Theme.Accents[i];
                var box = _boxes[i];
                var selected = accent.Key == _value;
                Draw.Fill(g, box, Theme.S(12), selected ? accent.Soft : i == _hover ? Theme.Hover : Theme.Surface);
                Draw.Stroke(g, box, Theme.S(12), selected ? accent.Primary : Theme.Border, selected ? 1.8f : 1f);
                var dot = new RectangleF(box.X + Theme.S(14), box.Y + (box.Height - Theme.S(24)) / 2, Theme.S(24), Theme.S(24));
                using (var brush = new SolidBrush(accent.Primary))
                    g.FillEllipse(brush, dot);
                if (selected)
                    Draw.Glyph(g, Icons.Check, Theme.Icon(8.25f), Color.White, Rectangle.Round(dot));
                Draw.Text(g, accent.Name, selected ? Theme.BodyStrong : Theme.Body, Theme.Text,
                    Rectangle.Round(new RectangleF(dot.Right + Theme.S(10), box.Y, box.Right - dot.Right - Theme.S(14), box.Height)));
            }
        }

        private int HitTest(Point point) => Array.FindIndex(_boxes, box => box.Contains(point));

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var index = HitTest(e.Location);
            if (index != _hover) { _hover = index; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var index = HitTest(e.Location);
            if (e.Button != MouseButtons.Left || index < 0 || Theme.Accents[index].Key == _value)
                return;
            _value = Theme.Accents[index].Key;
            Invalidate();
            Changed?.Invoke(this, _value);
        }
    }
}
