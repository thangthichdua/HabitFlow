using HabitFlow.BLL;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Pages;

/// <summary>
/// Trang trong vùng nội dung của shell (một trang mỗi lần): đầu trang cố định + thân cuộn được.
/// Mỗi lần được mở lại, shell gọi Reload() để lấy dữ liệu mới nhất qua các Service của BLL.
/// </summary>
public abstract class Page : Form
{
    protected Page(AppServices services, frmMain shell, string title, string subtitle = "")
    {
        Services = services;
        Shell = shell;
        TopLevel = false;
        FormBorderStyle = FormBorderStyle.None;
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        Font = Theme.Body;
        Guard = new Guard(this);
        Padding = new Padding(Theme.S(Theme.PagePadX), Theme.S(18), Theme.S(Theme.PagePadX) - Theme.S(12), 0);
        Header = new PageHeader(title, subtitle) { Dock = DockStyle.Top, Height = Theme.S(76), Padding = new Padding(0, 0, Theme.S(12), 0) };
        Scroller = new ScrollHost { Dock = DockStyle.Fill };
        Body.Padding = new Padding(0, Theme.S(6), Theme.S(12), Theme.S(32));
        Controls.Add(Scroller);
        Controls.Add(Header);
    }

    protected AppServices Services { get; }
    protected frmMain Shell { get; }
    protected UserSession Session => Shell.Session;
    protected Guard Guard { get; }
    protected PageHeader Header { get; }
    protected ScrollHost Scroller { get; }
    protected Stack Body => Scroller.Content;
    protected DateTime Now => Services.Clock.Now;
    protected DateOnly Today => DateOnly.FromDateTime(Services.Clock.Now);

    /// <summary>Nhập lượng thực tế (ví dụ đọc được 12/20 trang) trong khung nổi cạnh dòng.</summary>
    protected void EditProgress(Control anchor, Rectangle area, OccurrenceRecord record)
    {
        var o = record.Occurrence;
        var panel = new Panel { Width = Theme.S(280), BackColor = Theme.Surface };
        var field = new NumberField($"Thực tế ({record.Unit}) · mục tiêu {Format.Number(o.TargetSnapshot)}") { Width = panel.Width };
        field.Value = o.ActualValue ?? 0;
        var save = new AppButton("Lưu", ButtonKind.Primary, compact: true);
        var full = new AppButton("Đủ mục tiêu", ButtonKind.Soft, compact: true);
        panel.Controls.AddRange([field, save, full]);
        save.Location = new Point(panel.Width - save.PreferredSize.Width, field.Bottom + Theme.S(4));
        full.Location = new Point(save.Left - full.PreferredSize.Width - Theme.S(8), field.Bottom + Theme.S(4));
        panel.Height = Math.Max(save.Bottom, full.Bottom);
        var drop = Popover.Show(anchor, area, panel);
        field.Input.SelectAll();
        field.FocusInput();
        void Commit(decimal value)
        {
            if (value < 0)
            {
                field.Error = "Không nhận số âm.";
                return;
            }

            if (Guard.Run(() => Services.Journals.Record(Session, o.Id, value),
                    value >= o.TargetSnapshot ? $"Đã ghi {Format.Number(value)} {record.Unit} · đạt mục tiêu" : $"Đã ghi {Format.Number(value)}/{Format.Number(o.TargetSnapshot)} {record.Unit}"))
            {
                drop.Close();
                BeginInvoke(Reload);
            }
        }
        save.Click += (_, _) => { if (field.TryRead(out var v, "Thực tế")) Commit(v); };
        full.Click += (_, _) => Commit(o.TargetSnapshot);
        field.Input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && field.TryRead(out var v, "Thực tế")) { e.SuppressKeyPress = true; Commit(v); } };
    }

    public abstract void Reload();

    /// <summary>Dựng lại toàn bộ thân trang trong một lần (tránh nháy khi thay nhiều thẻ).</summary>
    protected void Rebuild(Action build)
    {
        var scroll = Scroller.VerticalScroll.Value;
        Scroller.SuspendLayout();
        Body.SuspendLayout();
        foreach (Control c in Body.Controls.Cast<Control>().ToList())
            c.Dispose();
        Body.Controls.Clear();
        build();
        Body.ResumeLayout(true);
        Scroller.ResumeLayout(true);
        Scroller.AutoScrollPosition = new Point(0, scroll);
    }
}
