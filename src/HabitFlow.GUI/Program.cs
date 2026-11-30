using System.Globalization;
using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;

namespace HabitFlow.GUI;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Theme.Initialize();
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Text.Vietnamese;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowUnexpected(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowUnexpected(e.ExceptionObject as Exception);
        // Mọi đoạn code sau await (lưu, xuất tệp…) quay về luồng giao diện, kể cả ở màn đăng nhập mở trước Application.Run.
        // Phải đặt sau SetUnhandledExceptionMode vì context này tạo một control ẩn.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        AppServices services;
        UserSession? session;
        try
        {
            services = new AppServices(AppSettings.Load(AppContext.BaseDirectory));
            session = services.RememberedLogin.Restore();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không khởi động được cơ sở dữ liệu.\n\n{ex.Message}", "HabitFlow", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var systemTheme = Theme.WatchWindowsSettings();
        // Đăng xuất quay lại màn đăng nhập; đóng màn đăng nhập thì thoát.
        while (true)
        {
            if (session == null)
            {
                Theme.UseColorMode("system");
                Theme.UseAccent(null);
                using var login = new frm000_dang_nhap(services);
                if (login.ShowDialog() != DialogResult.OK || login.Session is null)
                    return;
                session = login.Session;
            }
            using var shell = new frmMain(services, session);
            Application.Run(shell);
            if (!shell.LoggedOut)
                return;
            session = null;
        }
    }

    private static void ShowUnexpected(Exception? ex)
    {
        var message = ex is HabitFlowException ? ex.Message : "Đã xảy ra lỗi ngoài dự kiến. Thao tác chưa được lưu.\n\nChi tiết: " + ex?.Message;
        MessageBox.Show(message, "HabitFlow", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
