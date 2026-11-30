using HabitFlow.Domain;

namespace HabitFlow.BLL;

/// <summary>Nguồn thời gian; test tiêm đồng hồ giả để kiểm biên ngày/giờ.</summary>
public interface IClock
{
    DateTime Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}

public interface IPasswordHasher
{
    (string Hash, string Salt) Hash(string password);
    bool Verify(string password, string hash, string salt);
}

/// <summary>Mỗi thao tác nghiệp vụ mở một Unit of Work = một transaction; Dispose khi chưa Commit thì rollback.</summary>
public interface IUnitOfWorkFactory
{
    IUnitOfWork Begin();
}

public interface IUnitOfWork : IDisposable
{
    IUserRepository Users { get; }
    ICategoryRepository Categories { get; }
    IHabitRepository Habits { get; }
    IPlanRepository Plans { get; }
    IOccurrenceRepository Occurrences { get; }
    IJournalRepository Journals { get; }
    void Commit();
}

public interface IUserRepository
{
    User? FindById(int id);
    User? FindByUsername(string username);
    User? FindByRememberToken(string tokenHash);
    void SetRememberToken(int userId, string tokenHash);
    void RevokeRememberToken(string tokenHash);
    IReadOnlyList<User> List();
    void Add(User user);
    void Update(User user);
}

public sealed record CategorySummary(HabitCategory Category, int HabitCount);

public interface ICategoryRepository
{
    IReadOnlyList<CategorySummary> ListByUser(int userId);
    HabitCategory? FindById(int id);
    void Add(HabitCategory category);
    void Update(HabitCategory category);
    void Delete(int id);
}

public interface IHabitRepository
{
    IReadOnlyList<Habit> ListByUser(int userId);
    Habit? FindById(int id);
    void Add(Habit habit);
    void Update(Habit habit);
    /// <summary>Thói quen đã nằm trong ít nhất một kế hoạch (có lịch hoặc lịch sử).</summary>
    bool IsUsed(int habitId);
    void Delete(int habitId);
}

public interface IPlanRepository
{
    IReadOnlyList<Plan> ListByUser(int userId);
    Plan? FindById(int id);

    /// <summary>Thêm kế hoạch cùng PlanHabits (+ thứ trong tuần) và gán Id.</summary>
    void Add(Plan plan);

    /// <summary>Cập nhật kế hoạch, đồng bộ PlanHabits: thêm mới, sửa, xóa dòng không còn trong aggregate.</summary>
    void Update(Plan plan);
}

/// <summary>Bộ lọc lượt thực hiện; To tính trọn ngày.</summary>
public sealed record OccurrenceFilter(
    DateOnly? From = null,
    DateOnly? To = null,
    int? CategoryId = null,
    int? HabitId = null,
    int? PlanId = null,
    OccurrenceStatus? Status = null,
    IReadOnlyCollection<PlanStatus>? PlanStatuses = null,
    int? ExcludePlanId = null);

/// <summary>Một lượt kèm thông tin hiển thị (một truy vấn JOIN, tránh N+1).</summary>
public sealed record OccurrenceRecord(
    HabitOccurrence Occurrence,
    int PlanId,
    string PlanName,
    PlanStatus PlanStatus,
    int HabitId,
    string HabitName,
    string Unit,
    int CategoryId,
    string CategoryName,
    string CategoryColor,
    int DurationMinutes,
    int? ReminderMinutesBefore)
{
    public DateTime EndsAt => Occurrence.DueAt.AddMinutes(DurationMinutes);

    public TimeSlot Slot => new(Occurrence.DueAt, EndsAt, HabitName);
}

public interface IOccurrenceRepository
{
    IReadOnlyList<OccurrenceRecord> Search(int userId, OccurrenceFilter filter);
    IReadOnlyList<OccurrenceRecord> FindByIds(int userId, IReadOnlyCollection<int> occurrenceIds);
    void AddRange(IEnumerable<HabitOccurrence> occurrences);
    void Update(HabitOccurrence occurrence);

    /// <summary>Xóa các lượt chưa có nhật ký nào của kế hoạch, từ mốc notBefore trở đi.</summary>
    int DeleteUnrecorded(int planId, DateTime notBefore);

    int CountRecorded(int planHabitId);
}

public sealed record JournalSummary(int JournalId, DateOnly JournalDate, int EntryCount, int DoneCount);

public interface IJournalRepository
{
    DailyJournal? FindByDate(int userId, DateOnly date);
    IReadOnlyList<JournalSummary> ListSummaries(int userId);

    /// <summary>Thêm hoặc cập nhật nhật ký và upsert các dòng.</summary>
    void Save(DailyJournal journal);
}
