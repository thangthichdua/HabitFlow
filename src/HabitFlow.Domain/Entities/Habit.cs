namespace HabitFlow.Domain;

/// <summary>Định nghĩa một thói quen. BR09: chỉ tạo được từ một danh mục đã lưu của chính chủ.</summary>
public sealed class Habit
{
    public int Id { get; internal set; }
    public int UserId { get; }
    public int CategoryId { get; private set; }
    public string Name { get; private set; }
    public string Unit { get; private set; }
    public decimal DefaultTarget { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTime CreatedAt { get; }

    public Habit(HabitCategory category, string name, string unit, decimal defaultTarget, DateTime now)
    {
        UserId = category.UserId;
        CategoryId = EnsureUsable(category);
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);
        CreatedAt = now;
    }

    private Habit(int id, int userId, int categoryId, string name, string unit, decimal defaultTarget, bool isArchived, DateTime createdAt)
    {
        Id = id;
        UserId = userId;
        CategoryId = categoryId;
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);
        IsArchived = isArchived;
        CreatedAt = createdAt;
    }

    public void Update(string name, string unit, decimal defaultTarget) =>
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);

    public void MoveTo(HabitCategory category) => CategoryId = EnsureUsable(category);

    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;

    internal static Habit Restore(int id, int userId, int categoryId, string name, string unit, decimal defaultTarget,
        bool isArchived, DateTime createdAt) =>
        new(id, userId, categoryId, name, unit, defaultTarget, isArchived, createdAt);

    private int EnsureUsable(HabitCategory category)
    {
        if (category.UserId != UserId)
            throw new BusinessRuleException("BR09", "Danh mục không thuộc tài khoản của bạn.");
        if (category.Id <= 0)
            throw new BusinessRuleException("BR09", "Hãy lưu danh mục trước khi gán thói quen vào.");
        return category.Id;
    }

    private static (string, string, decimal) Valid(string name, string unit, decimal defaultTarget)
    {
        if (defaultTarget <= 0)
            throw new ValidationException(nameof(DefaultTarget), "Mục tiêu mặc định phải lớn hơn 0.");
        return (Text.Required(name, nameof(Name), "Tên thói quen", 100),
            Text.Required(unit, nameof(Unit), "Đơn vị", 20),
            defaultTarget);
    }
}
