namespace HabitFlow.GUI.Design;

/// <summary>Một màu nhấn: màu chính và các sắc độ suy ra (hover, nền nhạt, chữ trên nền nhạt).</summary>
public sealed record Accent(string Key, string Name, Color Primary)
{
    public Color Hover => Draw.Shade(Primary, -0.10);
    public Color Soft => Draw.Blend(Primary, Color.White, 0.90);
    public Color SoftStrong => Draw.Blend(Primary, Color.White, 0.80);
    public Color OnSoft => Draw.Shade(Primary, -0.18);
}

/// <summary>
/// Design System: bảng màu, kiểu chữ, khoảng cách, bo góc. Mọi control đọc màu ở đây nên đổi màu nhấn
/// (Cài đặt → Giao diện) chỉ cần dựng lại trang.
/// </summary>
public static class Theme
{
    public static readonly Accent[] Accents =
    [
        new("indigo", "Chàm", ColorTranslator.FromHtml("#5B5BEB")),
        new("blue", "Xanh dương", ColorTranslator.FromHtml("#2F7BEB")),
        new("violet", "Tím", ColorTranslator.FromHtml("#7C5CFA")),
        new("teal", "Xanh ngọc", ColorTranslator.FromHtml("#0E9F8E")),
    ];

    public static Accent Accent { get; private set; } = Accents[0];

    public static void UseAccent(string? key) => Accent = Accents.FirstOrDefault(a => a.Key == key) ?? Accents[0];

    // Nền và bề mặt
    public static readonly Color Bg = ColorTranslator.FromHtml("#F5F6FA");
    public static readonly Color Sidebar = ColorTranslator.FromHtml("#FAFAFC");
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceAlt = ColorTranslator.FromHtml("#F8F9FC");
    public static readonly Color Hover = ColorTranslator.FromHtml("#F1F2F7");
    public static readonly Color Pressed = ColorTranslator.FromHtml("#E8EAF1");
    public static readonly Color Border = ColorTranslator.FromHtml("#E6E8EF");
    public static readonly Color BorderStrong = ColorTranslator.FromHtml("#D3D7E1");
    public static readonly Color Divider = ColorTranslator.FromHtml("#EFF1F5");

    // Chữ
    public static readonly Color Text = ColorTranslator.FromHtml("#1B1F2E");
    public static readonly Color Text2 = ColorTranslator.FromHtml("#565E72");
    public static readonly Color Muted = ColorTranslator.FromHtml("#8D93A6");

    // Trạng thái
    public static readonly Color Success = ColorTranslator.FromHtml("#1F9D63");
    public static readonly Color SuccessSoft = ColorTranslator.FromHtml("#E4F5EC");
    public static readonly Color Warning = ColorTranslator.FromHtml("#D48806");
    public static readonly Color WarningSoft = ColorTranslator.FromHtml("#FFF4DE");
    public static readonly Color Danger = ColorTranslator.FromHtml("#E5484D");
    public static readonly Color DangerSoft = ColorTranslator.FromHtml("#FDECEC");
    public static readonly Color Flame = ColorTranslator.FromHtml("#F97316");
    public static readonly Color Gold = ColorTranslator.FromHtml("#F5A524");

    public static Color Primary => Accent.Primary;
    public static Color PrimaryHover => Accent.Hover;
    public static Color PrimarySoft => Accent.Soft;
    public static Color OnPrimarySoft => Accent.OnSoft;

    /// <summary>Bảng màu cho danh mục: dịu, đủ tương phản với chữ trắng trên nền đậm và chữ màu trên nền nhạt.</summary>
    public static readonly string[] CategoryColors =
        ["#2FA66A", "#3B82F6", "#8B5CF6", "#F59E0B", "#EF4444", "#EC4899", "#14B8A6", "#6366F1", "#84CC16", "#64748B"];

    /// <summary>Màu danh mục từ mã #RRGGBB; mã lỗi thì dùng màu nhấn.</summary>
    public static Color ColorOf(string? html)
    {
        try { return string.IsNullOrWhiteSpace(html) ? Primary : ColorTranslator.FromHtml(html); }
        catch (Exception) { return Primary; }
    }

    public static string Html(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    // Kích thước (px ở 96 DPI, nhân hệ số DPI khi dùng)
    public const int RadiusCard = 14, RadiusControl = 9, RadiusSmall = 6;
    public const int Gap = 16, GapLarge = 24, PagePadX = 32, PagePadTop = 26;

    public static float Scale { get; private set; } = 1f;

    public static void Initialize()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        Scale = g.DpiX / 96f;
    }

    public static int S(int px) => (int)Math.Round(px * Scale);

    public static float S(float px) => px * Scale;

    // Kiểu chữ
    private static readonly HashSet<string> Installed = new(
        new System.Drawing.Text.InstalledFontCollection().Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);

    private static string Pick(params string[] names) => names.FirstOrDefault(Installed.Contains) ?? "Segoe UI";

    public static readonly string BodyFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    public static readonly string SemiboldFamily = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    public static readonly string DisplayFamily = Pick("Segoe UI Variable Display Semib", "Segoe UI Semibold");
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");
    public static readonly string EmojiFamily = Pick("Segoe UI Emoji", "Segoe UI Symbol");

    private static readonly Dictionary<(string, float), Font> Fonts = [];

    private static Font Get(string family, float size) =>
        Fonts.TryGetValue((family, size), out var font) ? font : Fonts[(family, size)] = new Font(family, size);

    public static Font Caption => Get(BodyFamily, 8.25f);
    public static Font Small => Get(BodyFamily, 9f);
    public static Font SmallStrong => Get(SemiboldFamily, 9f);
    public static Font Body => Get(BodyFamily, 9.75f);
    public static Font BodyStrong => Get(SemiboldFamily, 9.75f);
    public static Font Title => Get(SemiboldFamily, 11.25f);
    public static Font H2 => Get(DisplayFamily, 13.5f);
    public static Font H1 => Get(DisplayFamily, 17.25f);
    public static Font Kpi => Get(DisplayFamily, 20.25f);

    public static Font Icon(float size = 11f) => Get(IconFamily, size);

    public static Font Emoji(float size = 14f) => Get(EmojiFamily, size);
}
