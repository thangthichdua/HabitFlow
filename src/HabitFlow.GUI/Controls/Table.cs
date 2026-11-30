using HabitFlow.BLL;
using HabitFlow.GUI.Design;

namespace HabitFlow.GUI.Controls;

/// <summary>
/// Bảng dữ liệu phong cách mới (dựa trên DataGridView): không kẻ dọc, hàng cao thoáng, rê chuột tô nhạt,
/// cột trạng thái vẽ thành "viên" màu. Dùng cho báo cáo R1–R3, lịch sử và quản lý tài khoản.
/// </summary>
public static class Table
{
    public static DataGridView Create()
    {
        var grid = new DataGridView
        {
            BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None,
            GridColor = Theme.Divider,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = Theme.S(38),
            EnableHeadersVisualStyles = false,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToResizeColumns = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            Font = Theme.Body,
            ScrollBars = ScrollBars.Vertical,
            StandardTab = true,
        };
        grid.RowTemplate.Height = Theme.S(42);
        var header = grid.ColumnHeadersDefaultCellStyle;
        header.BackColor = Theme.SurfaceAlt;
        header.ForeColor = Theme.Text2;
        header.Font = Theme.SmallStrong;
        header.SelectionBackColor = Theme.SurfaceAlt;
        header.Padding = new Padding(Theme.S(10), 0, Theme.S(10), 0);
        var cell = grid.DefaultCellStyle;
        cell.BackColor = Theme.Surface;
        cell.ForeColor = Theme.Text;
        cell.SelectionBackColor = Theme.PrimarySoft;
        cell.SelectionForeColor = Theme.Text;
        cell.Padding = new Padding(Theme.S(10), 0, Theme.S(10), 0);

        var hover = -1;
        grid.CellMouseEnter += (_, e) => SetHover(e.RowIndex);
        grid.MouseLeave += (_, _) => SetHover(-1);
        void SetHover(int row)
        {
            if (hover == row)
                return;
            if (hover >= 0 && hover < grid.Rows.Count)
                grid.Rows[hover].DefaultCellStyle.BackColor = Color.Empty;
            hover = row;
            if (row >= 0 && row < grid.Rows.Count && grid.Rows[row].DefaultCellStyle.BackColor == Color.Empty)
                grid.Rows[row].DefaultCellStyle.BackColor = Theme.SurfaceAlt;
        }
        grid.CellPainting += PaintPill;
        return grid;
    }

    public static DataGridViewTextBoxColumn Column(this DataGridView grid, string name, string header, float weight = 100, bool numeric = false, bool pill = false)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name, HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable, Tag = pill ? "pill" : null,
        };
        if (numeric)
        {
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        grid.Columns.Add(column);
        return column;
    }

    /// <summary>Màu viên trạng thái theo chữ hiển thị.</summary>
    public static (Color Fore, Color Back) PillColors(string text) => text switch
    {
        "Hoàn thành" or "Hoàn tất" or "Hoạt động" or "Đang chạy" => (Theme.Success, Theme.SuccessSoft),
        "Bỏ lỡ" or "Đã hủy" or "Đã khóa" => (Theme.Danger, Theme.DangerSoft),
        "Chờ" or "Chờ ghi bù" or "Nháp" => (Theme.Warning, Theme.WarningSoft),
        _ => (Theme.Text2, Theme.Hover),
    };

    private static void PaintPill(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Tag as string != "pill" || e.Graphics is null)
            return;
        e.PaintBackground(e.CellBounds, true);
        var text = e.FormattedValue?.ToString() ?? "";
        if (text.Length > 0)
        {
            var (fore, back) = PillColors(text);
            var h = Theme.S(24);
            Draw.Pill(e.Graphics, text, Theme.SmallStrong, fore, back, e.CellBounds.X + Theme.S(10), e.CellBounds.Y + (e.CellBounds.Height - h) / 2, h);
        }
        e.Handled = true;
    }

    /// <summary>Chuyển bảng đang hiển thị thành ReportTable cho bộ xuất Excel/PDF (giữ nguyên chữ đã định dạng).</summary>
    public static ReportTable ToReport(DataGridView grid, string title, string subtitle)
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

    /// <summary>Chiều cao vừa đủ cho n hàng (bảng nằm trong trang cuộn, không tự cuộn riêng).</summary>
    public static void FitRows(DataGridView grid, int minRows = 3, int maxRows = 14)
    {
        var rows = Math.Clamp(grid.Rows.Count, minRows, maxRows);
        grid.Height = grid.ColumnHeadersHeight + rows * grid.RowTemplate.Height + 2;
    }
}
