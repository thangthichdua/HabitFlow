namespace HabitFlow.Domain;

/// <summary>
/// Giới hạn chung cho mọi số lượng (mục tiêu, kết quả thực tế). SQLite lưu số dạng REAL: giá trị quá lớn bị làm tròn
/// và đọc lại vượt phạm vi decimal, nên chặn ngay từ Domain một mức trần hợp lý cho thói quen cá nhân.
/// </summary>
public static class Quantity
{
    public const decimal Max = 1_000_000m;

    public static void EnsureWithinMax(decimal value, string field, string label)
    {
        if (value > Max)
            throw new ValidationException(field, $"{label} tối đa {Max.ToString("#,0", Text.Vietnamese)}.");
    }
}
