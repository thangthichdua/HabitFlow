using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;

namespace HabitFlow.GUI.Dialogs;

/// <summary>Admin tạo tài khoản mới (UC08).</summary>
public sealed class dlg006_tai_khoan : ModalForm
{
    public dlg006_tai_khoan(AppServices services, frmMain shell) : base("Thêm tài khoản", "Tài khoản mới đăng nhập được ngay.", 520, 560)
    {
        var username = Content.Add(new TextField("Tên đăng nhập", "vd. nguyen.an", "3–50 ký tự: chữ không dấu, số, dấu chấm, gạch dưới"));
        var fullName = Content.Add(new TextField("Họ và tên"));
        var role = new SelectField("Vai trò");
        role.SetItems([new Choice((int)UserRole.Member, "Thành viên (Member)"), new Choice((int)UserRole.Admin, "Quản trị viên (Admin)")]);
        Content.Add(role);
        var password = Content.Add(new TextField("Mật khẩu", password: true, hint: $"Ít nhất {AuthService.MinPasswordLength} ký tự"));
        var guard = new Guard(this).Field("Username", username).Field("FullName", fullName).Field("NewPassword", password).Field("Password", password);
        var save = AddFooter(new AppButton("Tạo tài khoản", ButtonKind.Primary, Icons.Check));
        save.Click += (_, _) =>
        {
            if (guard.Run(() => services.Accounts.Create(shell.Session, username.Text, fullName.Text, (UserRole)(role.SelectedId ?? 1), password.Text)))
            {
                Toast.Show(shell, $"Đã tạo tài khoản \"{username.Text.Trim()}\"");
                DialogResult = DialogResult.OK;
                Close();
            }
        };
        var cancel = AddFooter(new AppButton("Hủy"));
        cancel.Click += (_, _) => Close();
        CancelButton = cancel;
        Shown += (_, _) => username.FocusInput();
    }
}
