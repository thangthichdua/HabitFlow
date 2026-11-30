namespace HabitFlow.Domain;

/// <summary>Định nghĩa một thói quen. BR09: chỉ tạo được từ một danh mục đã lưu của chính chủ.</summary>
public sealed partial class Habit
{
    public const string DefaultIcon = "star";

    public int Id { get; internal set; }
    public int UserId { get; }
    public int CategoryId { get; private set; }
    public string Name { get; private set; }
    public string Unit { get; private set; }
    public decimal DefaultTarget { get; private set; }
    public string Icon { get; private set; } = DefaultIcon;
    public string? Description { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTime CreatedAt { get; }

    public Habit(HabitCategory category, string name, string unit, decimal defaultTarget, DateTime now,
        string? icon = null, string? description = null)
    {
        UserId = category.UserId;
        CategoryId = EnsureUsable(category);
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);
        Describe(icon ?? DefaultIcon, description);
        CreatedAt = now;
    }

    private Habit(int id, int userId, int categoryId, string name, string unit, decimal defaultTarget, bool isArchived, DateTime createdAt,
        string icon, string? description)
    {
        Id = id;
        UserId = userId;
        CategoryId = categoryId;
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);
        Describe(icon, description);
        IsArchived = isArchived;
        CreatedAt = createdAt;
    }

    public void Update(string name, string unit, decimal defaultTarget) =>
        (Name, Unit, DefaultTarget) = Valid(name, unit, defaultTarget);

    /// <summary>Biểu tượng (khóa ngắn, giao diện tự ánh xạ sang hình) và mô tả – chỉ để hiển thị, không ảnh hưởng quy tắc.</summary>
    public void Describe(string icon, string? description)
    {
        icon = Text.Normalize(icon).ToLowerInvariant();
        if (!IconKey().IsMatch(icon))
            throw new ValidationException(nameof(Icon), "Biểu tượng không hợp lệ.");
        Icon = icon;
        Description = Text.Optional(description, nameof(Description), "Mô tả", 200);
    }

    public void MoveTo(HabitCategory category) => CategoryId = EnsureUsable(category);

    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;

    internal static Habit Restore(int id, int userId, int categoryId, string name, string unit, decimal defaultTarget,
        bool isArchived, DateTime createdAt, string icon = DefaultIcon, string? description = null) =>
        new(id, userId, categoryId, name, unit, defaultTarget, isArchived, createdAt, icon, description);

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
        Quantity.EnsureWithinMax(defaultTarget, nameof(DefaultTarget), "Mục tiêu mặc định");
        return (Text.Required(name, nameof(Name), "Tên thói quen", 100),
            Text.Required(unit, nameof(Unit), "Đơn vị", 20),
            defaultTarget);
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[a-z0-9-]{1,30}$")]
    private static partial System.Text.RegularExpressions.Regex IconKey();
}
