namespace HabitFlow.GUI.Design;

/// <summary>Ký tự icon trong font Segoe Fluent Icons (đã kiểm hiển thị trên Windows 11, có bản MDL2 cho Windows 10).</summary>
public static class Icons
{
    public const string Home = "", Habits = "", Goals = "", Calendar = "", Stats = "", Settings = "",
        Users = "", Logout = "", Add = "", More = "", Edit = "", Delete = "", Search = "",
        Close = "", Check = "", Back = "", Forward = "", ChevronDown = "", ChevronUp = "",
        Info = "", Warning = "", Clock = "", History = "", Bell = "", Palette = "", Key = "",
        Lock = "", Person = "", Download = "", Archive = "", Filter = "", Flag = "",
        Star = "", Heart = "", Lightning = "", Database = "", Eye = "", List = "", Refresh = "",
        Folder = "", Sun = "", Moon = "", Target = "";
}

/// <summary>Biểu tượng thói quen: khóa lưu trong CSDL (Habits.Icon) ↔ emoji đơn sắc tô theo màu danh mục.</summary>
public static class HabitIcons
{
    public sealed record Item(string Key, string Emoji, string Label);

    public static readonly Item[] All =
    [
        new("run", "🏃", "Chạy bộ"), new("walk", "🚶", "Đi bộ"), new("bike", "🚴", "Đạp xe"), new("swim", "🏊", "Bơi"),
        new("gym", "💪", "Tập luyện"), new("yoga", "🧘", "Thiền / yoga"), new("water", "💧", "Uống nước"), new("food", "🥗", "Ăn uống"),
        new("fruit", "🍎", "Trái cây"), new("sleep", "🌙", "Ngủ"), new("alarm", "⏰", "Dậy sớm"), new("tooth", "🦷", "Vệ sinh"),
        new("book", "📚", "Đọc"), new("write", "✍", "Viết"), new("memo", "📝", "Ghi chép"), new("study", "🎓", "Học"),
        new("language", "🗣", "Ngoại ngữ"), new("code", "💻", "Lập trình"), new("music", "🎵", "Âm nhạc"), new("art", "🎨", "Vẽ"),
        new("heart", "❤", "Sức khỏe"), new("pill", "💊", "Thuốc"), new("money", "💰", "Tài chính"), new("clean", "🧹", "Dọn dẹp"),
        new("plant", "🌱", "Cây xanh"), new("sun", "☀", "Ngoài trời"), new("pray", "🙏", "Biết ơn"), new("target", "🎯", "Mục tiêu"),
        new("fire", "🔥", "Thử thách"), new("star", "⭐", "Khác"),
    ];

    public static string Emoji(string? key) => All.FirstOrDefault(i => i.Key == key)?.Emoji ?? "⭐";
}
