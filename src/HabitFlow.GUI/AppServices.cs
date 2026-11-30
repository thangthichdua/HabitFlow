using System.Text.Json;
using HabitFlow.BLL;
using HabitFlow.DAL;
using HabitFlow.Domain;
using HabitFlow.GUI.Export;
using HabitFlow.GUI.State;

namespace HabitFlow.GUI;

public sealed record AppSettings(string DatabasePath, int ReminderPollSeconds)
{
    /// <summary>Đọc appsettings.json cạnh tệp chạy; thiếu tệp hoặc thiếu khóa thì dùng giá trị mặc định.</summary>
    public static AppSettings Load(string baseDirectory)
    {
        var path = Path.Combine(baseDirectory, "appsettings.json");
        var database = "Data/habitflow.db";
        var poll = 60;
        if (File.Exists(path))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var root = json.RootElement;
            if (root.TryGetProperty("Database", out var db) && db.TryGetProperty("Path", out var p) && p.GetString() is { Length: > 0 } value)
                database = value;
            if (root.TryGetProperty("Reminder", out var reminder) && reminder.TryGetProperty("PollSeconds", out var s) && s.TryGetInt32(out var seconds))
                poll = Math.Clamp(seconds, 5, 3600);
        }
        return new AppSettings(Path.GetFullPath(database, baseDirectory), poll);
    }
}

/// <summary>Composition Root: nơi duy nhất biết lớp cụ thể của DAL; Form chỉ dùng Service của BLL.</summary>
public sealed class AppServices
{
    public AppSettings Settings { get; }
    public AuthService Auth { get; }
    public RememberedLogin RememberedLogin { get; }
    public AccountService Accounts { get; }
    public CategoryService Categories { get; }
    public HabitService Habits { get; }
    public PlanService Plans { get; }
    public JournalService Journals { get; }
    public ReportService Reports { get; }
    public ReminderService Reminders { get; }
    public IClock Clock { get; }
    public RecurrenceRuleFactory Rules { get; }
    public int SchemaVersion => SqliteDatabase.SchemaVersion;
    public IReadOnlyList<IReportExporter> Exporters { get; } = [new ExcelReportExporter(), new PdfReportExporter()];

    public AppServices(AppSettings settings)
    {
        Settings = settings;
        var database = new SqliteDatabase(settings.DatabasePath);
        var rules = Rules = RecurrenceRuleFactory.CreateDefault();
        var work = new SqliteUnitOfWorkFactory(database, rules);
        var hasher = new Pbkdf2PasswordHasher();
        Clock = new SystemClock();

        // Lần chạy đầu: tạo bảng rồi nạp dữ liệu mẫu, dời mốc về hôm nay để demo luôn có "hôm nay".
        if (database.EnsureCreated())
        {
            try { new DemoDataSeeder(work, hasher, rules).Seed(DateOnly.FromDateTime(Clock.Now)); }
            catch
            {
                // Không để lại CSDL nạp dở: lần chạy sau sẽ tạo lại từ đầu.
                File.Delete(settings.DatabasePath);
                throw;
            }
        }

        Auth = new AuthService(work, hasher, Clock);
        RememberedLogin = new RememberedLogin(Auth, settings.DatabasePath);
        Accounts = new AccountService(work, hasher, Clock);
        Categories = new CategoryService(work);
        Habits = new HabitService(work, Clock);
        Plans = new PlanService(work, Clock, rules);
        Journals = new JournalService(work, Clock);
        Reports = new ReportService(work, Clock);
        Reminders = new ReminderService(work, Clock);
    }
}
