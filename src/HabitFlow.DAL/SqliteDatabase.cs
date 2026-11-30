using System.Globalization;
using Dapper;
using HabitFlow.BLL;
using HabitFlow.Domain;
using Microsoft.Data.Sqlite;

namespace HabitFlow.DAL;

/// <summary>Tệp CSDL SQLite: tạo lược đồ lần đầu chạy (schema.sql nhúng trong DLL).</summary>
public sealed class SqliteDatabase
{
    public string Path { get; }
    private readonly string _connectionString;

    public SqliteDatabase(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            // Chương trình khác đang giữ khóa ghi: chờ tối đa 5 giây rồi báo lỗi, không treo giao diện 30 giây.
            DefaultTimeout = 5
        }.ToString();
    }

    public SqliteConnection Open()
    {
        try
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            return connection;
        }
        catch (SqliteException ex)
        {
            throw new DataAccessException($"Không mở được cơ sở dữ liệu tại \"{Path}\".", ex);
        }
    }

    /// <summary>Tạo bảng nếu CSDL còn rỗng; trả về true nếu vừa tạo mới (để nạp dữ liệu mẫu).</summary>
    public bool EnsureCreated()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        using var connection = Open();
        return DbSession.Guard(() => CreateOrMigrate(connection));
    }

    private static bool CreateOrMigrate(SqliteConnection connection)
    {
        if (connection.ExecuteScalar<long>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Users'") > 0)
        {
            Migrate(connection);
            return false;
        }
        using var stream = typeof(SqliteDatabase).Assembly.GetManifestResourceStream("HabitFlow.schema.sql")!;
        using var reader = new StreamReader(stream);
        connection.Execute(reader.ReadToEnd());
        return true;
    }

    public const int SchemaVersion = 4;

    /// <summary>Nâng cấp tệp CSDL tạo bởi phiên bản cũ: thêm cột, giữ nguyên dữ liệu (một transaction).</summary>
    private static void Migrate(SqliteConnection connection)
    {
        if (connection.ExecuteScalar<long>("PRAGMA user_version") >= SchemaVersion)
            return;
        using var transaction = connection.BeginTransaction();
        bool Has(string table, string column) =>
            connection.ExecuteScalar<long>($"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = @column", new { column }, transaction) > 0;
        if (!Has("Habits", "Icon"))
            connection.Execute("ALTER TABLE Habits ADD COLUMN Icon TEXT NOT NULL DEFAULT 'star' CHECK (length(Icon) BETWEEN 1 AND 30)", transaction: transaction);
        if (!Has("Habits", "Description"))
            connection.Execute("ALTER TABLE Habits ADD COLUMN Description TEXT CHECK (Description IS NULL OR length(Description) <= 200)", transaction: transaction);
        if (!Has("Plans", "Priority"))
            connection.Execute("ALTER TABLE Plans ADD COLUMN Priority TEXT NOT NULL DEFAULT 'Medium' CHECK (Priority IN ('Low', 'Medium', 'High'))", transaction: transaction);
        if (!Has("PlanHabits", "ScheduleStartDate"))
            connection.Execute("ALTER TABLE PlanHabits ADD COLUMN ScheduleStartDate TEXT", transaction: transaction);
        if (!Has("Users", "RememberTokenHash"))
            connection.Execute("ALTER TABLE Users ADD COLUMN RememberTokenHash TEXT", transaction: transaction);
        connection.Execute($"PRAGMA user_version = {SchemaVersion}", transaction: transaction);
        transaction.Commit();
    }
}

public sealed class SqliteUnitOfWorkFactory(SqliteDatabase database, RecurrenceRuleFactory rules) : IUnitOfWorkFactory
{
    public IUnitOfWork Begin() => new SqliteUnitOfWork(database.Open(), rules);
}

/// <summary>Một kết nối + một transaction dùng chung cho mọi repository; Dispose khi chưa Commit thì Rollback.</summary>
public sealed class SqliteUnitOfWork : IUnitOfWork
{
    private readonly SqliteConnection _connection;
    private readonly SqliteTransaction _transaction;
    private bool _committed;

    internal SqliteUnitOfWork(SqliteConnection connection, RecurrenceRuleFactory rules)
    {
        _connection = connection;
        // BeginTransaction mở "BEGIN IMMEDIATE" (giành khóa ghi ngay) nên cũng phải đi qua Guard.
        try { _transaction = DbSession.Guard(() => connection.BeginTransaction()); }
        catch
        {
            connection.Dispose();
            throw;
        }
        var session = new DbSession(connection, _transaction);
        Users = new UserRepository(session);
        Categories = new CategoryRepository(session);
        Habits = new HabitRepository(session);
        Plans = new PlanRepository(session, rules);
        Occurrences = new OccurrenceRepository(session);
        Journals = new JournalRepository(session);
    }

    public IUserRepository Users { get; }
    public ICategoryRepository Categories { get; }
    public IHabitRepository Habits { get; }
    public IPlanRepository Plans { get; }
    public IOccurrenceRepository Occurrences { get; }
    public IJournalRepository Journals { get; }

    public void Commit()
    {
        DbSession.Guard(() => _transaction.Commit());
        _committed = true;
    }

    public void Dispose()
    {
        if (!_committed)
            _transaction.Rollback();
        _transaction.Dispose();
        _connection.Dispose();
    }
}

/// <summary>Cầu nối Dapper: luôn chạy trong transaction hiện hành, đổi SqliteException thành DataAccessException tiếng Việt.</summary>
internal sealed class DbSession(SqliteConnection connection, SqliteTransaction transaction)
{
    public List<T> Query<T>(string sql, object? args = null) => Guard(() => connection.Query<T>(sql, args, transaction).AsList());

    public T? QueryFirst<T>(string sql, object? args = null) => Guard(() => connection.QueryFirstOrDefault<T>(sql, args, transaction));

    public int Execute(string sql, object? args = null) => Guard(() => connection.Execute(sql, args, transaction));

    public int Insert(string sql, object? args = null) =>
        Guard(() => (int)connection.ExecuteScalar<long>(sql + "; SELECT last_insert_rowid();", args, transaction));

    public static void Guard(Action action) => Guard(() => { action(); return 0; });

    public static T Guard<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (SqliteException ex)
        {
            throw new DataAccessException(ex.SqliteErrorCode switch
            {
                19 => "Dữ liệu vi phạm ràng buộc của cơ sở dữ liệu (trùng lặp hoặc đang được sử dụng).",
                5 or 6 => "Cơ sở dữ liệu đang bị chương trình khác khóa, hãy thử lại.",
                8 => "Tệp cơ sở dữ liệu đang ở chế độ chỉ đọc, không lưu được thay đổi.",
                11 or 26 => "Tệp cơ sở dữ liệu bị hỏng hoặc không phải tệp SQLite.",
                _ => "Lỗi truy cập cơ sở dữ liệu."
            }, ex);
        }
        catch (System.Data.DataException ex)
        {
            // Giá trị trong tệp không đổi được sang kiểu C# (ví dụ số vượt phạm vi decimal do sửa tay CSDL).
            throw new DataAccessException("Cơ sở dữ liệu chứa giá trị không đọc được (vượt giới hạn cho phép).", ex);
        }
    }
}

/// <summary>Định dạng thời gian cố định khi lưu (TEXT ISO-8601) để so sánh chuỗi đúng thứ tự, không phụ thuộc culture máy.</summary>
internal static class Sql
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm";

    public static string Text(DateTime value) => value.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    public static string? Text(DateTime? value) => value is { } v ? Text(v) : null;

    public static string Text(DateOnly value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    public static string Text(TimeOnly value) => value.ToString(TimeFormat, CultureInfo.InvariantCulture);

    public static DateTime DateTimeOf(string value) => DateTime.ParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture);

    public static DateTime? OptionalDateTimeOf(string? value) => value is null ? null : DateTimeOf(value);

    public static DateOnly DateOf(string value) => DateOnly.ParseExact(value, DateFormat, CultureInfo.InvariantCulture);

    public static TimeOnly TimeOf(string value) => TimeOnly.ParseExact(value, TimeFormat, CultureInfo.InvariantCulture);

    public static T EnumOf<T>(string value) where T : struct, Enum => Enum.Parse<T>(value);
}
