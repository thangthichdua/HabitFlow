using System.Text.Json;

namespace HabitFlow.GUI.State;

/// <summary>
/// Tùy chọn giao diện của từng người dùng (màu nhấn, trang mở đầu, nhắc nhở). Lưu thành tệp JSON cạnh CSDL,
/// mỗi tài khoản một tệp; tệp hỏng hoặc thiếu thì dùng mặc định.
/// </summary>
public sealed class UserPreferences
{
    public string ColorMode { get; set; } = "system";
    public string Accent { get; set; } = "indigo";
    public string StartPage { get; set; } = "dashboard";
    public bool Reminders { get; set; } = true;
    public bool ReminderSound { get; set; } = true;
    public int DefaultReminderMinutes { get; set; } = 10;

    private static string PathOf(string databasePath, string username) =>
        Path.Combine(Path.GetDirectoryName(databasePath)!, "prefs", $"{username.ToLowerInvariant()}.json");

    public static UserPreferences Load(string databasePath, string username)
    {
        try
        {
            var path = PathOf(databasePath, username);
            return File.Exists(path) ? JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    /// <summary>Trả về false nếu không ghi được (thư mục chỉ đọc…); giao diện báo lỗi nhưng vẫn áp dụng trong phiên.</summary>
    public bool Save(string databasePath, string username)
    {
        try
        {
            var path = PathOf(databasePath, username);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
