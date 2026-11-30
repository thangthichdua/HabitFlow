namespace HabitFlow.GUI.Design;

/// <summary>Một màu nhấn: màu chính và các sắc độ suy ra (hover, nền nhạt, chữ trên nền nhạt).</summary>
public sealed record Accent(string Key, string Name, Color Primary)
{
    public Color Hover => Draw.Shade(Primary, -0.10);
    public Color Soft => Draw.Tint(Primary, 0.90);
    public Color SoftStrong => Draw.Tint(Primary, 0.80);
    public Color OnSoft => Draw.Shade(Primary, Theme.IsDark ? 0.56 : -0.18);
}

/// <summary>
/// Design System: bảng màu, kiểu chữ, khoảng cách, bo góc. Mọi control đọc màu ở đây nên đổi màu nhấn
/// (Cài đặt → Giao diện) chỉ cần dựng lại trang.
/// </summary>
public static partial class Theme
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
    private static readonly ThemeTone BgTone = new(0xF5F6FA, 0x141722);
    public static Color Bg => BgTone.Value;
    private static readonly ThemeTone SidebarTone = new(0xFAFAFC, 0x191D2A);
    public static Color Sidebar => SidebarTone.Value;
    private static readonly ThemeTone SurfaceTone = new(0xFFFFFF, 0x202534);
    public static Color Surface => SurfaceTone.Value;
    private static readonly ThemeTone SurfaceAltTone = new(0xF8F9FC, 0x252B3B);
    public static Color SurfaceAlt => SurfaceAltTone.Value;
    private static readonly ThemeTone HoverTone = new(0xF1F2F7, 0x2C3245);
    public static Color Hover => HoverTone.Value;
    private static readonly ThemeTone PressedTone = new(0xE8EAF1, 0x343C50);
    public static Color Pressed => PressedTone.Value;
    private static readonly ThemeTone BorderTone = new(0xE6E8EF, 0x384055);
    public static Color Border => BorderTone.Value;
    private static readonly ThemeTone BorderStrongTone = new(0xD3D7E1, 0x515B71);
    public static Color BorderStrong => BorderStrongTone.Value;
    private static readonly ThemeTone DividerTone = new(0xEFF1F5, 0x31384A);
    public static Color Divider => DividerTone.Value;

    // Chữ
    private static readonly ThemeTone TextTone = new(0x1B1F2E, 0xF2F4FA);
    public static Color Text => TextTone.Value;
    private static readonly ThemeTone Text2Tone = new(0x565E72, 0xC6CCDB);
    public static Color Text2 => Text2Tone.Value;
    private static readonly ThemeTone MutedTone = new(0x8D93A6, 0xA5AEC3);
    public static Color Muted => MutedTone.Value;

    // Trạng thái
    private static readonly ThemeTone SuccessTone = new(0x1F9D63, 0x67D4A1);
    public static Color Success => SuccessTone.Value;
    private static readonly ThemeTone SuccessSoftTone = new(0xE4F5EC, 0x203D34);
    public static Color SuccessSoft => SuccessSoftTone.Value;
    private static readonly ThemeTone WarningTone = new(0xD48806, 0xF4BB63);
    public static Color Warning => WarningTone.Value;
    private static readonly ThemeTone WarningSoftTone = new(0xFFF4DE, 0x403421);
    public static Color WarningSoft => WarningSoftTone.Value;
    private static readonly ThemeTone DangerTone = new(0xE5484D, 0xFF9098);
    public static Color Danger => DangerTone.Value;
    private static readonly ThemeTone DangerSoftTone = new(0xFDECEC, 0x452A34);
    public static Color DangerSoft => DangerSoftTone.Value;
    private static readonly ThemeTone FlameTone = new(0xF97316, 0xFF995D);
    public static Color Flame => FlameTone.Value;
    private static readonly ThemeTone GoldTone = new(0xF5A524, 0xF5BC5B);
    public static Color Gold => GoldTone.Value;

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
