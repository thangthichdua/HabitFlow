using System.Text.RegularExpressions;

namespace HabitFlow.Domain;

/// <summary>Danh mục do người dùng tự tạo và tự sắp xếp; màu dùng cho khối trên lịch biểu.</summary>
public sealed partial class HabitCategory
{
    public const string DefaultColor = "#B4561E";

    public int Id { get; internal set; }
    public int UserId { get; }
    public string Name { get; private set; }
    public int SortOrder { get; private set; }
    public string Color { get; private set; }

    public HabitCategory(int userId, string name, int sortOrder, string? color = null)
    {
        UserId = userId;
        Name = ValidName(name);
        SortOrder = sortOrder;
        Color = ValidColor(color ?? DefaultColor);
    }

    public void Rename(string name) => Name = ValidName(name);

    public void ChangeColor(string color) => Color = ValidColor(color);

    public void MoveTo(int sortOrder) => SortOrder = sortOrder;

    internal static HabitCategory Restore(int id, int userId, string name, int sortOrder, string color) =>
        new(userId, name, sortOrder, color) { Id = id };

    private static string ValidName(string name) => Text.Required(name, nameof(Name), "Tên danh mục", 50);

    private static string ValidColor(string color) =>
        ColorPattern().IsMatch(color)
            ? color.ToUpperInvariant()
            : throw new ValidationException(nameof(Color), "Màu phải có dạng #RRGGBB.");

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}
