using HabitFlow.GUI.Controls;
using Microsoft.Win32;

namespace HabitFlow.GUI.Design;

public static partial class Theme
{
    private sealed class ThemeTone
    {
        internal static readonly List<ThemeTone> All = [];
        public Color Light { get; }
        public Color Dark { get; }
        public Color Value => IsDark ? Dark : Light;

        public ThemeTone(int light, int dark)
        {
            Light = Color.FromArgb(light | unchecked((int)0xFF000000));
            Dark = Color.FromArgb(dark | unchecked((int)0xFF000000));
            All.Add(this);
        }
    }

    public static bool IsDark { get; private set; }
    private static string _mode = "system";

    private static bool WindowsUsesDarkApps()
    {
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public static void UseColorMode(string? mode)
    {
        _mode = mode is "dark" or "light" ? mode : "system";
        bool dark = _mode == "dark" || (_mode == "system" && WindowsUsesDarkApps());
        if (dark == IsDark) return;

        var previousSoft = PrimarySoft;
        var previousInk = OnPrimarySoft;
        var colors = ThemeTone.All.ToDictionary(tone => tone.Value.ToArgb(), tone => dark ? tone.Dark : tone.Light);
        IsDark = dark;
        colors[previousSoft.ToArgb()] = PrimarySoft;
        colors[previousInk.ToArgb()] = OnPrimarySoft;

        Color Map(Color value) => colors.GetValueOrDefault(value.ToArgb(), value);
        foreach (var window in Application.OpenForms.Cast<Form>().ToArray())
        {
            if (window.IsDisposed) continue;
            Recolor(window);
            if (window.FormBorderStyle != FormBorderStyle.None && window.IsHandleCreated)
                Native.CaptionColor(window.Handle, Sidebar, Text);
            window.Invalidate(true);
        }

        // Recolor existing editors in place so Windows theme changes preserve input, focus and scroll.
        void Recolor(Control control)
        {
            var back = Map(control.BackColor);
            var fore = Map(control.ForeColor);
            if (back != control.BackColor) control.BackColor = back;
            if (fore != control.ForeColor) control.ForeColor = fore;
            if (control is DataGridView grid)
            {
                grid.BackgroundColor = Surface;
                grid.GridColor = Divider;
                grid.ColumnHeadersDefaultCellStyle.BackColor = grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAlt;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Text2;
                grid.DefaultCellStyle.BackColor = Surface;
                grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = Text;
                grid.DefaultCellStyle.SelectionBackColor = PrimarySoft;
                foreach (DataGridViewRow row in grid.Rows)
                    if (row.HasDefaultCellStyle) row.DefaultCellStyle.BackColor = Map(row.DefaultCellStyle.BackColor);
            }
            foreach (Control child in control.Controls) Recolor(child);
        }
    }

    internal static IDisposable WatchWindowsSettings() => new WindowsSettingsListener();

    private sealed class WindowsSettingsListener : IDisposable
    {
        private readonly SynchronizationContext _ui = SynchronizationContext.Current!;
        public WindowsSettingsListener() => SystemEvents.UserPreferenceChanged += OnChange;
        private void OnChange(object sender, UserPreferenceChangedEventArgs e) =>
            _ui.Post(_ => { if (_mode == "system") UseColorMode("system"); }, null);
        public void Dispose() => SystemEvents.UserPreferenceChanged -= OnChange;
    }
}
