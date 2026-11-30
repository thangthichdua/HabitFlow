using HabitFlow.BLL;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>Form con hiển thị trong vùng giữa của shell, mỗi lần một form (quyết định D1).</summary>
public class ChildForm : Form
{
    protected AppServices Services { get; }
    protected frmMain Shell { get; }
    protected UserSession Session => Shell.Session;
    protected Guard Guard { get; }

    protected ChildForm(AppServices services, frmMain shell)
    {
        Services = services;
        Shell = shell;
        Guard = new Guard(this);
        TopLevel = false;
        FormBorderStyle = FormBorderStyle.None;
        Dock = DockStyle.Fill;
        BackColor = Theme.Surface;
        Font = Theme.Body;
        Padding = new Padding(16, 12, 16, 12);
    }

    /// <summary>Nạp lại dữ liệu mỗi lần form được mở hoặc quay lại.</summary>
    public virtual void Reload() { }
}
