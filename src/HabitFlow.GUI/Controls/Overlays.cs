using System.Runtime.InteropServices;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

internal static class Native
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>Windows 11: bo góc cửa sổ không viền (bỏ qua êm trên Windows 10).</summary>
    public static void RoundCorners(IntPtr hwnd, bool small = false)
    {
        var preference = small ? 3 : 2; // DWMWCP_ROUNDSMALL / DWMWCP_ROUND
        _ = DwmSetWindowAttribute(hwnd, 33, ref preference, sizeof(int));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetClassLongPtr(IntPtr hWnd, int index, IntPtr value);

    /// <summary>Gắn icon vào lớp cửa sổ: taskbar dùng icon này khi hỏi WM_GETICON lúc app đang bận khởi tạo bị quá giờ.</summary>
    public static void ClassIcon(IntPtr hwnd, Icon icon)
    {
        SetClassLongPtr(hwnd, -14, icon.Handle); // GCLP_HICON
        SetClassLongPtr(hwnd, -34, icon.Handle); // GCLP_HICONSM
    }

    /// <summary>Windows 11: tô thanh tiêu đề cùng màu thanh bên để khung cửa sổ liền mạch.</summary>
    public static void CaptionColor(IntPtr hwnd, Color back, Color text)
    {
        var dark = Theme.IsDark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
        var bg = back.R | back.G << 8 | back.B << 16;
        var fg = text.R | text.G << 8 | text.B << 16;
        _ = DwmSetWindowAttribute(hwnd, 35, ref bg, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, 36, ref fg, sizeof(int));
    }

    /// <summary>Kéo cửa sổ không viền bằng vùng tiêu đề tự vẽ.</summary>
    public static void DragWindow(Form form)
    {
        ReleaseCapture();
        SendMessage(form.Handle, 0xA1, 2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
    }
}

public enum ToastKind { Success, Error, Info }

/// <summary>Thông báo nổi góc dưới phải cửa sổ chính, tự ẩn sau vài giây; không lấy focus của người dùng.</summary>
public sealed class Toast : Form
{
    private static readonly List<Toast> Open = [];
    private readonly string _message;
    private readonly ToastKind _kind;

    private Toast(string message, ToastKind kind)
    {
        (_message, _kind) = (message, kind);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(36, 41, 57);
        Font = Theme.Body;
        var width = Math.Min(Theme.S(420), Draw.Measure(message, Theme.Body).Width + Theme.S(72));
        Size = new Size(width, Theme.S(48));
        Opacity = 0;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        Click += (_, _) => Dismiss();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return cp;
        }
    }

    public static void Show(Form? owner, string message, ToastKind kind = ToastKind.Success)
    {
        if (owner is null || owner.IsDisposed)
            return;
        if (owner.InvokeRequired)
        {
            // Toast phải được tạo trên luồng giao diện (ví dụ khi gọi sau một tác vụ nền).
            owner.BeginInvoke(() => Show(owner, message, kind));
            return;
        }
        if (!owner.Visible)
            return;
        var toast = new Toast(message, kind) { Owner = owner };
        Open.Add(toast);
        toast.Restack();
        toast.Show(owner);
        Native.RoundCorners(toast.Handle);
        Animator.Run(toast, "fade", 180, t => toast.Opacity = t * 0.97);
        var timer = new System.Windows.Forms.Timer { Interval = kind == ToastKind.Error ? 5000 : 2800 };
        timer.Tick += (_, _) => { timer.Dispose(); toast.Dismiss(); };
        timer.Start();
    }

    private void Restack()
    {
        var owner = Owner!;
        var bottom = owner.PointToScreen(new Point(0, owner.ClientSize.Height)).Y - Theme.S(24);
        var right = owner.PointToScreen(new Point(owner.ClientSize.Width, 0)).X - Theme.S(24);
        foreach (var toast in Enumerable.Reverse(Open))
        {
            bottom -= toast.Height;
            toast.Location = new Point(right - toast.Width, bottom);
            bottom -= Theme.S(10);
        }
    }

    private void Dismiss()
    {
        if (IsDisposed)
            return;
        Animator.Run(this, "fade", 200, t => Opacity = (1 - t) * 0.97, () =>
        {
            Open.Remove(this);
            Close();
            Dispose();
        });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Draw.Smooth(g);
        var (glyph, color) = _kind switch
        {
            ToastKind.Error => (Icons.Warning, Theme.Danger),
            ToastKind.Info => (Icons.Info, Draw.Shade(Theme.Primary, 0.60)),
            _ => (Icons.Check, ColorTranslator.FromHtml("#4ADE80")),
        };
        var circle = new Rectangle(Theme.S(14), (Height - Theme.S(22)) / 2, Theme.S(22), Theme.S(22));
        using (var brush = new SolidBrush(Draw.Alpha(color, 60)))
            g.FillEllipse(brush, circle);
        Draw.Glyph(g, glyph, Theme.Icon(9f), color, circle);
        Draw.Text(g, _message, Theme.Body, Color.White, new Rectangle(circle.Right + Theme.S(12), 0, Width - circle.Right - Theme.S(26), Height));
    }
}

/// <summary>Lớp phủ tối mờ sau hộp thoại để tập trung vào nội dung đang sửa.</summary>
internal sealed class Dimmer : Form
{
    public Dimmer(Form owner)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(18, 22, 40);
        Opacity = 0;
        Bounds = owner.RectangleToScreen(owner.ClientRectangle);
        Owner = owner;
    }

    protected override bool ShowWithoutActivation => true;

    public void FadeIn()
    {
        Show();
        Animator.Run(this, "fade", 160, t => Opacity = t * 0.32);
    }
}

/// <summary>
/// Hộp thoại (modal) của Design System: không viền, bo góc, tiêu đề + nút đóng, thân cuộn được,
/// chân hộp thoại chứa nút hành động bên phải. Esc để đóng; kéo bằng vùng tiêu đề.
/// </summary>
public class ModalForm : Form
{
    private readonly string _title;
    private readonly string? _subtitle;
    private readonly Panel _header;
    private readonly FlowLayoutPanel _footer;
    private readonly FlowLayoutPanel _footerLeft;

    protected ModalForm(string title, string? subtitle, int width, int height)
    {
        (_title, _subtitle) = (title, subtitle);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Theme.Surface;
        Font = Theme.Body;
        Size = new Size(Theme.S(width), Theme.S(height));
        Text = title;

        _header = new HeaderBar(this) { Dock = DockStyle.Top, Height = Theme.S(subtitle is null ? 64 : 76) };
        var close = new IconButton(Icons.Close, "Đóng (Esc)") { Anchor = AnchorStyles.Top | AnchorStyles.Right };
        close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _header.Controls.Add(close);
        _header.Resize += (_, _) => close.Location = new Point(_header.Width - close.Width - Theme.S(16), Theme.S(18));

        var footerBar = new Panel { Dock = DockStyle.Bottom, Height = Theme.S(68), BackColor = Theme.Surface };
        _footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Surface,
            Padding = new Padding(0, Theme.S(16), Theme.S(18), Theme.S(16)), WrapContents = false,
        };
        _footerLeft = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Theme.Surface,
            Padding = new Padding(Theme.S(20), Theme.S(16), 0, Theme.S(16)), WrapContents = false,
        };
        footerBar.Controls.AddRange([_footer, _footerLeft]);
        Body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface, Padding = new Padding(Theme.S(24), Theme.S(4), Theme.S(24), Theme.S(8)) };
        Content = new Stack { BackColor = Theme.Surface, Gap = Theme.S(4), Location = new Point(Theme.S(24), Theme.S(4)) };
        Body.Controls.Add(Content);
        // Chừa sẵn bề rộng thanh cuộn: nội dung không giãn/co và không bị thanh cuộn che khi phần dưới hiện/ẩn.
        Body.Resize += (_, _) => Content.Width = Body.Width - Theme.S(48) - SystemInformation.VerticalScrollBarWidth;
        Controls.AddRange([Body, footerBar, _header]);
    }

    protected Panel Body { get; }

    /// <summary>Thân hộp thoại: các ô nhập xếp dọc, rộng hết khung.</summary>
    protected Stack Content { get; }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.RoundCorners(Handle);
    }

    /// <summary>Thêm nút ở chân hộp thoại (nút thêm trước nằm ngoài cùng bên phải).</summary>
    protected T AddFooter<T>(T button) where T : Control
    {
        button.Margin = new Padding(Theme.S(10), 0, 0, 0);
        _footer.Controls.Add(button);
        return button;
    }

    /// <summary>Nút ở góc trái chân hộp thoại (ví dụ Xóa), tách xa nút chính để tránh bấm nhầm.</summary>
    protected T AddFooterLeft<T>(T control) where T : Control
    {
        control.Margin = Padding.Empty;
        _footerLeft.Controls.Add(control);
        return control;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }

    /// <summary>Hiện modal với lớp phủ mờ trên cửa sổ chủ.</summary>
    public DialogResult ShowModal(IWin32Window owner)
    {
        var form = owner as Form ?? (owner as Control)?.FindForm();
        var root = form;
        while (root?.Owner != null && root.TopLevel && root is ModalForm)
            root = root.Owner;
        using var dim = root is { IsDisposed: false, Visible: true } && root is not ModalForm ? new Dimmer(root) : null;
        dim?.FadeIn();
        try { return ShowDialog(owner); }
        finally { dim?.Close(); }
    }

    private sealed class HeaderBar : Panel
    {
        private readonly ModalForm _form;

        public HeaderBar(ModalForm form)
        {
            _form = form;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Surface;
            MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Native.DragWindow(_form); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Text(e.Graphics, _form._title, Theme.H2, Theme.Text, new Rectangle(Theme.S(24), Theme.S(18), Width - Theme.S(80), Theme.S(28)));
            if (_form._subtitle != null)
                Draw.Text(e.Graphics, _form._subtitle, Theme.Body, Theme.Text2, new Rectangle(Theme.S(24), Theme.S(46), Width - Theme.S(80), Theme.S(20)));
        }
    }
}

/// <summary>Hộp xác nhận trước thao tác không hoàn tác được (xóa, hủy mục tiêu…).</summary>
public sealed class ConfirmDialog : ModalForm
{
    private ConfirmDialog(string title, string message, string confirm, bool danger) : base(title, null, 440, 230)
    {
        var text = new Label
        {
            Text = message, Font = Theme.Body, ForeColor = Theme.Text2, AutoSize = false, UseMnemonic = false,
            Height = Theme.S(64), BackColor = Theme.Surface,
        };
        Content.Add(text);
        var ok = AddFooter(new AppButton(confirm, danger ? ButtonKind.Danger : ButtonKind.Primary));
        ok.DialogResult = DialogResult.OK;
        var cancel = AddFooter(new AppButton("Hủy bỏ", ButtonKind.Secondary));
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => cancel.Focus(); // nút an toàn được chọn sẵn
    }

    public static bool Ask(IWin32Window owner, string title, string message, string confirm = "Xác nhận", bool danger = false)
    {
        using var dialog = new ConfirmDialog(title, message, confirm, danger);
        return dialog.ShowModal(owner) == DialogResult.OK;
    }
}

/// <summary>Hộp nhập một giá trị (ví dụ mật khẩu mới khi Admin đặt lại).</summary>
public sealed class PromptDialog : ModalForm
{
    private readonly TextField _field;

    private PromptDialog(string title, string caption, bool password) : base(title, null, 420, 250)
    {
        _field = Content.Add(new TextField(caption, password: password));
        var ok = AddFooter(new AppButton("Đồng ý", ButtonKind.Primary));
        ok.DialogResult = DialogResult.OK;
        var cancel = AddFooter(new AppButton("Hủy bỏ"));
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => _field.FocusInput();
    }

    public static string? Ask(IWin32Window owner, string title, string caption, bool password = false)
    {
        using var dialog = new PromptDialog(title, caption, password);
        return dialog.ShowModal(owner) == DialogResult.OK ? dialog._field.Text : null;
    }
}

/// <summary>Khung nổi nhỏ gắn với một vị trí (nhập nhanh giá trị thực tế…); đóng khi bấm ra ngoài.</summary>
public static class Popover
{
    public static ToolStripDropDown Show(Control anchor, Rectangle area, Control content)
    {
        var host = new Panel { BackColor = Theme.Surface, Padding = new Padding(Theme.S(14)), Size = content.Size + new Size(Theme.S(28), Theme.S(28)) };
        content.Location = new Point(Theme.S(14), Theme.S(14));
        host.Controls.Add(content);
        var drop = new ToolStripDropDown { Padding = Padding.Empty, DropShadowEnabled = true, BackColor = Theme.Surface };
        drop.Items.Add(new ToolStripControlHost(host) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false, Size = host.Size });
        drop.AutoSize = false;
        drop.Size = new Size(host.Width + Theme.S(4), host.Height + Theme.S(4)); // viền + đổ bóng của ToolStripDropDown
        drop.Closed += (_, _) => MenuRenderer.DisposeLater(anchor, drop);
        drop.Show(anchor, new Point(area.X, area.Bottom + Theme.S(4)));
        return drop;
    }
}
