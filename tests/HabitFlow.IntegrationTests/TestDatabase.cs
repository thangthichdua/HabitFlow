using Dapper;
using HabitFlow.BLL;
using HabitFlow.DAL;
using HabitFlow.Domain;

namespace HabitFlow.IntegrationTests;

public sealed class FakeClock(DateTime now) : IClock
{
    public DateTime Now { get; set; } = now;
}

/// <summary>Mỗi test một tệp SQLite riêng (đã nạp dữ liệu mẫu theo mốc 30/11/2026), xóa khi xong.</summary>
public sealed class TestDatabase : IDisposable
{
    public static readonly DateTime Noon = new(2026, 11, 30, 12, 0, 0);

    public SqliteDatabase Database { get; }
    public RecurrenceRuleFactory Rules { get; } = RecurrenceRuleFactory.CreateDefault();
    public IPasswordHasher Hasher { get; } = new Pbkdf2PasswordHasher();
    public FakeClock Clock { get; } = new(Noon);
    public IUnitOfWorkFactory Work { get; }

    public TestDatabase(bool seed = true)
    {
        var path = Path.Combine(Path.GetTempPath(), "habitflow-tests", $"{Guid.NewGuid():N}.db");
        Database = new SqliteDatabase(path);
        Database.EnsureCreated();
        Work = new SqliteUnitOfWorkFactory(Database, Rules);
        if (seed)
            new DemoDataSeeder(Work, Hasher, Rules).Seed(DemoDataSeeder.ReferenceDay);
    }

    public PlanService Plans(IUnitOfWorkFactory? work = null) => new(work ?? Work, Clock, Rules);
    public JournalService Journals => new(Work, Clock);
    public ReportService Reports => new(Work, Clock);
    public CategoryService Categories => new(Work);
    public AuthService Auth => new(Work, Hasher, Clock);

    public UserSession Session(string username)
    {
        using var work = Work.Begin();
        return UserSession.Of(work.Users.FindByUsername(username)!);
    }

    public int PlanId(UserSession session, string name) => Plans().List(session).Single(p => p.Name == name).Id;

    public T Scalar<T>(string sql, object? args = null)
    {
        using var connection = Database.Open();
        return connection.ExecuteScalar<T>(sql, args)!;
    }

    public void Dispose()
    {
        if (File.Exists(Database.Path))
            File.Delete(Database.Path);
    }
}
