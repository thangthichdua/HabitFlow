using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.DAL;

internal sealed class UserRepository(DbSession db) : IUserRepository
{
    private const string Select = "SELECT UserId, Username, FullName, Role, PasswordHash, PasswordSalt, IsLocked, FailedLoginCount, CreatedAt FROM Users";

    public User? FindById(int id) => Map(db.QueryFirst<Row>($"{Select} WHERE UserId = @id", new { id }));

    public User? FindByUsername(string username) => Map(db.QueryFirst<Row>($"{Select} WHERE Username = @username", new { username }));

    public User? FindByRememberToken(string tokenHash) =>
        Map(db.QueryFirst<Row>($"{Select} WHERE RememberTokenHash = @tokenHash AND IsLocked = 0", new { tokenHash }));

    public void SetRememberToken(int userId, string tokenHash) =>
        db.Execute("UPDATE Users SET RememberTokenHash = @tokenHash WHERE UserId = @userId", new { userId, tokenHash });

    public void RevokeRememberToken(string tokenHash) =>
        db.Execute("UPDATE Users SET RememberTokenHash = NULL WHERE RememberTokenHash = @tokenHash", new { tokenHash });

    public IReadOnlyList<User> List() => db.Query<Row>($"{Select} ORDER BY Username").Select(r => Map(r)!).ToList();

    public void Add(User user) => user.Id = db.Insert(
        """
        INSERT INTO Users (Username, FullName, Role, PasswordHash, PasswordSalt, IsLocked, FailedLoginCount, CreatedAt)
        VALUES (@Username, @FullName, @Role, @PasswordHash, @PasswordSalt, @IsLocked, @FailedLoginCount, @CreatedAt)
        """, Args(user));

    public void Update(User user) => db.Execute(
        """
        UPDATE Users SET FullName = @FullName, PasswordHash = @PasswordHash, PasswordSalt = @PasswordSalt,
               IsLocked = @IsLocked, FailedLoginCount = @FailedLoginCount,
               RememberTokenHash = CASE WHEN @IsLocked OR PasswordHash <> @PasswordHash THEN NULL ELSE RememberTokenHash END
        WHERE UserId = @Id
        """, Args(user));

    private static object Args(User u) => new
    {
        u.Id, u.Username, u.FullName, Role = u.Role.ToString(), u.PasswordHash, u.PasswordSalt, u.IsLocked, u.FailedLoginCount,
        CreatedAt = Sql.Text(u.CreatedAt)
    };

    private static User? Map(Row? r) => r is null
        ? null
        : User.Restore(r.UserId, r.Username, r.FullName, Sql.EnumOf<UserRole>(r.Role), r.PasswordHash, r.PasswordSalt,
            r.IsLocked, r.FailedLoginCount, Sql.DateTimeOf(r.CreatedAt));

    private sealed class Row
    {
        public int UserId { get; init; }
        public string Username { get; init; } = "";
        public string FullName { get; init; } = "";
        public string Role { get; init; } = "";
        public string PasswordHash { get; init; } = "";
        public string PasswordSalt { get; init; } = "";
        public bool IsLocked { get; init; }
        public int FailedLoginCount { get; init; }
        public string CreatedAt { get; init; } = "";
    }
}

internal sealed class CategoryRepository(DbSession db) : ICategoryRepository
{
    public IReadOnlyList<CategorySummary> ListByUser(int userId) => db.Query<Row>(
            """
            SELECT c.CategoryId, c.UserId, c.Name, c.SortOrder, c.Color, COUNT(h.HabitId) AS HabitCount
            FROM HabitCategories c LEFT JOIN Habits h ON h.CategoryId = c.CategoryId
            WHERE c.UserId = @userId
            GROUP BY c.CategoryId
            ORDER BY c.SortOrder, c.CategoryId
            """, new { userId })
        .Select(r => new CategorySummary(Map(r), r.HabitCount))
        .ToList();

    public HabitCategory? FindById(int id)
    {
        var row = db.QueryFirst<Row>("SELECT CategoryId, UserId, Name, SortOrder, Color, 0 AS HabitCount FROM HabitCategories WHERE CategoryId = @id", new { id });
        return row is null ? null : Map(row);
    }

    public void Add(HabitCategory c) => c.Id = db.Insert(
        "INSERT INTO HabitCategories (UserId, Name, SortOrder, Color) VALUES (@UserId, @Name, @SortOrder, @Color)", c);

    public void Update(HabitCategory c) => db.Execute(
        "UPDATE HabitCategories SET Name = @Name, SortOrder = @SortOrder, Color = @Color WHERE CategoryId = @Id", c);

    public void Delete(int id) => db.Execute("DELETE FROM HabitCategories WHERE CategoryId = @id", new { id });

    private static HabitCategory Map(Row r) => HabitCategory.Restore(r.CategoryId, r.UserId, r.Name, r.SortOrder, r.Color);

    private sealed class Row
    {
        public int CategoryId { get; init; }
        public int UserId { get; init; }
        public string Name { get; init; } = "";
        public int SortOrder { get; init; }
        public string Color { get; init; } = "";
        public int HabitCount { get; init; }
    }
}

internal sealed class HabitRepository(DbSession db) : IHabitRepository
{
    private const string Select = "SELECT HabitId, UserId, CategoryId, Name, Unit, DefaultTarget, IsArchived, CreatedAt, Icon, Description FROM Habits";

    public IReadOnlyList<Habit> ListByUser(int userId) =>
        db.Query<Row>($"{Select} WHERE UserId = @userId ORDER BY Name", new { userId }).Select(Map).ToList();

    public Habit? FindById(int id)
    {
        var row = db.QueryFirst<Row>($"{Select} WHERE HabitId = @id", new { id });
        return row is null ? null : Map(row);
    }

    public void Add(Habit h) => h.Id = db.Insert(
        """
        INSERT INTO Habits (UserId, CategoryId, Name, Unit, DefaultTarget, IsArchived, CreatedAt, Icon, Description)
        VALUES (@UserId, @CategoryId, @Name, @Unit, @DefaultTarget, @IsArchived, @CreatedAt, @Icon, @Description)
        """, Args(h));

    public void Update(Habit h) => db.Execute(
        """
        UPDATE Habits SET CategoryId = @CategoryId, Name = @Name, Unit = @Unit, DefaultTarget = @DefaultTarget, IsArchived = @IsArchived,
               Icon = @Icon, Description = @Description
        WHERE HabitId = @Id
        """, Args(h));

    public bool IsUsed(int habitId) =>
        db.QueryFirst<long>("SELECT COUNT(*) FROM PlanHabits WHERE HabitId = @habitId", new { habitId }) > 0;

    public void Delete(int habitId) => db.Execute("DELETE FROM Habits WHERE HabitId = @habitId", new { habitId });

    private static object Args(Habit h) => new
    {
        h.Id, h.UserId, h.CategoryId, h.Name, h.Unit, h.DefaultTarget, h.IsArchived, CreatedAt = Sql.Text(h.CreatedAt), h.Icon, h.Description
    };

    private static Habit Map(Row r) =>
        Habit.Restore(r.HabitId, r.UserId, r.CategoryId, r.Name, r.Unit, r.DefaultTarget, r.IsArchived, Sql.DateTimeOf(r.CreatedAt),
            r.Icon, r.Description);

    private sealed class Row
    {
        public int HabitId { get; init; }
        public int UserId { get; init; }
        public int CategoryId { get; init; }
        public string Name { get; init; } = "";
        public string Unit { get; init; } = "";
        public decimal DefaultTarget { get; init; }
        public bool IsArchived { get; init; }
        public string CreatedAt { get; init; } = "";
        public string Icon { get; init; } = Habit.DefaultIcon;
        public string? Description { get; init; }
    }
}
