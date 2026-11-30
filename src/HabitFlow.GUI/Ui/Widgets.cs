using System.ComponentModel;
using System.Drawing.Drawing2D;
using HabitFlow.BLL;

namespace HabitFlow.GUI.Ui;

/// <summary>Mục trong ComboBox; Id = null nghĩa là "Tất cả".</summary>
public sealed record Choice(int? Id, string Text)
{
    public override string ToString() => Text;

    public static Choice All { get; } = new(null, "Tất cả");
}

public static class ComboExtensions
{
    public static void Fill(this ComboBox combo, IEnumerable<Choice> items, int? select = null)
    {
        var keep = select ?? (combo.SelectedItem as Choice)?.Id;
        combo.BeginUpdate();
        combo.Items.Clear();
        foreach (var item in items)
            combo.Items.Add(item);
        combo.EndUpdate();
        var index = combo.Items.Cast<Choice>().ToList().FindIndex(c => c.Id == keep);
        combo.SelectedIndex = combo.Items.Count == 0 ? -1 : Math.Max(0, index);
    }

    public static int? SelectedId(this ComboBox combo) => (combo.SelectedItem as Choice)?.Id;
}

/// <summary>Thanh tiến độ phẳng có màu tùy chọn (ProgressBar của Windows không đổi màu được).</summary>
public sealed class ProgressLine : Control
{
    private decimal? _value;

    public ProgressLine()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 10;
        BarColor = Theme.Success;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BarColor { get; set; }

    /// <summary>Phần trăm 0–100; null = chưa có dữ liệu (chỉ vẽ nền).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal? Value
    {
        get => _value;
        set { _value = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var track = new SolidBrush(Theme.Track);
        e.Graphics.FillRectangle(track, ClientRectangle);
        if (_value is { } v && v > 0)
        {
            using var bar = new SolidBrush(BarColor);
            e.Graphics.FillRectangle(bar, 0, 0, (int)(Width * Math.Min(v, 100) / 100), Height);
        }
    }
}

/// <summary>Biểu đồ cột nhóm tự vẽ (GDI+): đủ cho R1/R2, không cần thêm thư viện biểu đồ.</summary>
public sealed class BarChart : Control
{
    private IReadOnlyList<(string Label, decimal[] Values)> _groups = [];

    public BarChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Font = Theme.Small;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] SeriesNames { get; set; } = [];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color[] SeriesColors { get; set; } = [Theme.Primary, Theme.Success];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal? FixedMax { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<decimal, string> Format { get; set; } = v => Theme.Number(v);

    public void SetData(IReadOnlyList<(string Label, decimal[] Values)> groups)
    {
        _groups = groups;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        using var border = new Pen(Theme.Border);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        using var titleFont = new Font(Theme.Label.FontFamily, 9.75f, FontStyle.Bold);
        using var ink = new SolidBrush(Theme.Ink);
        using var muted = new SolidBrush(Theme.Muted);
        g.DrawString(Title, titleFont, ink, 12, 8);

        // Chú thích chuỗi số liệu ở góc phải.
        var x = Width - 12f;
        for (var s = SeriesNames.Length - 1; s >= 0; s--)
        {
            var size = g.MeasureString(SeriesNames[s], Font);
            x -= size.Width;
            g.DrawString(SeriesNames[s], Font, muted, x, 9);
            using var swatch = new SolidBrush(SeriesColors[s % SeriesColors.Length]);
            x -= 14;
            g.FillRectangle(swatch, x, 12, 10, 10);
            x -= 12;
        }

        var plot = new RectangleF(44, 36, Width - 60, Height - 70);
        if (plot.Width < 40 || plot.Height < 30)
            return;
        if (_groups.Count == 0)
        {
            g.DrawString("Chưa có dữ liệu", Font, muted, plot.Left + plot.Width / 2 - 40, plot.Top + plot.Height / 2);
            return;
        }

        // Làm tròn trục lên bội số của 4 để vạch chia là số nguyên.
        var max = FixedMax ?? Math.Ceiling(Math.Max(1, _groups.SelectMany(gr => gr.Values).DefaultIfEmpty(0).Max()) / 4) * 4;
        using var grid = new Pen(Theme.Track);
        for (var i = 0; i <= 4; i++)
        {
            var y = plot.Bottom - plot.Height * i / 4;
            g.DrawLine(grid, plot.Left, y, plot.Right, y);
            var label = Format(max * i / 4);
            var size = g.MeasureString(label, Font);
            g.DrawString(label, Font, muted, plot.Left - size.Width - 4, y - size.Height / 2);
        }

        var series = _groups.Max(gr => gr.Values.Length);
        var slot = plot.Width / _groups.Count;
        var barWidth = Math.Min(48, slot * 0.7f / series);
        for (var i = 0; i < _groups.Count; i++)
        {
            var (label, values) = _groups[i];
            var start = plot.Left + slot * i + (slot - barWidth * series) / 2;
            for (var s = 0; s < values.Length; s++)
            {
                var h = (float)(plot.Height * (double)(Math.Min(values[s], max) / max));
                var bar = new RectangleF(start + s * barWidth, plot.Bottom - h, barWidth - 2, h);
                using var brush = new SolidBrush(SeriesColors[s % SeriesColors.Length]);
                g.FillRectangle(brush, bar);
                var text = Format(values[s]);
                var ts = g.MeasureString(text, Font);
                g.DrawString(text, Font, ink, bar.Left + (bar.Width - ts.Width) / 2, bar.Top - ts.Height);
            }
            var ls = g.MeasureString(label, Font);
            g.DrawString(label, Font, ink, plot.Left + slot * i + (slot - ls.Width) / 2, plot.Bottom + 4);
        }
    }
}

public static class GridExport
{
    /// <summary>Chuyển lưới đang hiển thị thành bảng báo cáo, giữ nguyên chữ đã định dạng.</summary>
    public static ReportTable ToTable(DataGridView grid, string title, string subtitle)
    {
        var columns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        var rows = grid.Rows.Cast<DataGridViewRow>()
            .Select(r => (IReadOnlyList<string>)columns.Select(c => r.Cells[c.Index].FormattedValue?.ToString() ?? "").ToList())
            .ToList();
        var numeric = columns.Select((c, i) => (c, i))
            .Where(x => x.c.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight)
            .Select(x => x.i).ToHashSet();
        return new ReportTable(title, subtitle, columns.Select(c => c.HeaderText).ToList(), rows, numeric);
    }
}
