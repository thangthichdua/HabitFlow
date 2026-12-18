using HabitFlow.BLL;
using HabitFlow.DAL;
using HabitFlow.GUI.Export;

namespace HabitFlow.Web;

/// <summary>Composition Root của bản web: giống AppServices của WinForms, chỉ khác chỗ ghi nhớ đăng nhập nằm ở trình duyệt.</summary>
public sealed class WebServices
{
    public string DatabasePath { get; }
    public int ReminderPollSeconds { get; }
    public AuthService Auth { get; }
    public AccountService Accounts { get; }
    public CategoryService Categories { get; }
    public HabitService Habits { get; }
    public PlanService Plans { get; }
    public JournalService Journals { get; }
    public ReportService Reports { get; }
    public ReminderService Reminders { get; }
    public IClock Clock { get; } = new SystemClock();
    public Domain.RecurrenceRuleFactory Rules { get; } = Domain.RecurrenceRuleFactory.CreateDefault();
    public int SchemaVersion => SqliteDatabase.SchemaVersion;
    public IReadOnlyList<IReportExporter> Exporters { get; } = [new ExcelReportExporter(), new PdfReportExporter()];

    public WebServices(string databasePath, int reminderPollSeconds)
    {
        DatabasePath = databasePath;
        ReminderPollSeconds = reminderPollSeconds;
        var database = new SqliteDatabase(databasePath);
        var work = new SqliteUnitOfWorkFactory(database, Rules);
        var hasher = new Pbkdf2PasswordHasher();
        if (database.EnsureCreated())
        {
            try { new DemoDataSeeder(work, hasher, Rules).Seed(DateOnly.FromDateTime(Clock.Now)); }
            catch
            {
                File.Delete(databasePath);
                throw;
            }
        }
        Auth = new AuthService(work, hasher, Clock);
        Accounts = new AccountService(work, hasher, Clock);
        Categories = new CategoryService(work);
        Habits = new HabitService(work, Clock);
        Plans = new PlanService(work, Clock, Rules);
        Journals = new JournalService(work, Clock);
        Reports = new ReportService(work, Clock);
        Reminders = new ReminderService(work, Clock);
    }
}
