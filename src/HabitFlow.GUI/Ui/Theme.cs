namespace HabitFlow.GUI.Ui;

/// <summary>Bộ màu và kiểu chữ lấy từ design system Stitch (docs/ui), quy về điều khiển WinForms phẳng.</summary>
public static class Theme
{
    public static readonly Color Primary = ColorTranslator.FromHtml("#173B57");
    public static readonly Color PrimarySelected = ColorTranslator.FromHtml("#E8F2FF");
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = ColorTranslator.FromHtml("#181C1E");
    public static readonly Color Muted = ColorTranslator.FromHtml("#5B5F62");
    public static readonly Color Panel = ColorTranslator.FromHtml("#F3F6F9");
    public static readonly Color PanelAlt = ColorTranslator.FromHtml("#EEF1F4");
    public static readonly Color Border = ColorTranslator.FromHtml("#D6DEE5");
    public static readonly Color Track = ColorTranslator.FromHtml("#E0E3E6");
    public static readonly Color Success = ColorTranslator.FromHtml("#2E7D32");
    public static readonly Color Danger = ColorTranslator.FromHtml("#C62828");
    public static readonly Color Warning = ColorTranslator.FromHtml("#F9A825");
    public static readonly Color WarningSoft = ColorTranslator.FromHtml("#FFF8E1");

    public static readonly Font Body = new("Segoe UI", 9.75f);
    public static readonly Font Small = new("Segoe UI", 9f);
    public static readonly Font Label = new("Segoe UI Semibold", 9.75f);
    public static readonly Font Title = new("Segoe UI Semibold", 10.5f);
    public static readonly Font Headline = new("Segoe UI Semibold", 15f);

    public static Color ColorOf(string? html, Color fallback)
    {
        try { return string.IsNullOrWhiteSpace(html) ? fallback : ColorTranslator.FromHtml(html); }
        catch (Exception) { return fallback; }
    }

    public static string Html(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static Button PrimaryButton(string text, EventHandler? onClick = null) => Button(text, onClick, true);

    public static Button SecondaryButton(string text, EventHandler? onClick = null) => Button(text, onClick, false);

    public static Button DangerButton(string text, EventHandler? onClick = null)
    {
        var button = Button(text, onClick, false);
        button.ForeColor = Danger;
        button.FlatAppearance.BorderColor = Danger;
        return button;
    }

    private static Button Button(string text, EventHandler? onClick, bool primary)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 30),
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(0, 0, 8, 0),
            FlatStyle = FlatStyle.Flat,
            Font = Label,
            BackColor = primary ? Primary : Surface,
            ForeColor = primary ? Color.White : Primary,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderColor = primary ? Primary : Border;
        if (onClick != null)
            button.Click += onClick;
        return button;
    }

    public static Label Heading(string text) => new()
    {
        Text = text, AutoSize = true, UseMnemonic = false, Font = Headline, ForeColor = Primary, Margin = new Padding(0, 0, 0, 8),
    };

    public static Label SectionTitle(string text) => new()
    {
        Text = text, AutoSize = true, UseMnemonic = false, Font = Title, ForeColor = Primary, Margin = new Padding(0, 4, 0, 4),
    };

    public static Label FieldLabel(string text) => new()
    {
        Text = text, AutoSize = true, UseMnemonic = false, Font = Label, ForeColor = Ink, Margin = new Padding(0, 6, 8, 2), Anchor = AnchorStyles.Left,
    };

    public static Label Hint(string text, Color? color = null) => new()
    {
        Text = text, AutoSize = true, UseMnemonic = false, Font = Small, ForeColor = color ?? Muted, Margin = new Padding(0, 2, 0, 6),
    };

    public static TextBox TextBox(int width = 220, bool password = false) => new()
    {
        Width = width, Font = Body, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = password, Margin = new Padding(0, 2, 16, 2),
    };

    public static ComboBox Combo(int width = 200) => new()
    {
        Width = width, Font = Body, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 16, 2),
    };

    public static DateTimePicker DatePicker() => new()
    {
        Width = 120, Font = Body, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Margin = new Padding(0, 2, 16, 2),
    };

    public static NumericUpDown Number(decimal min, decimal max, int decimals = 0, int width = 80) => new()
    {
        Minimum = min, Maximum = max, DecimalPlaces = decimals, Width = width, Font = Body, TextAlign = HorizontalAlignment.Right,
        Margin = new Padding(0, 2, 8, 2),
    };

    /// <summary>Panel nền xám có viền 1px, dùng cho nhóm nhập liệu.</summary>
    public static Panel Card(Control content, string? title = null)
    {
        var card = new BorderedPanel { BackColor = Panel, Padding = new Padding(12), Dock = DockStyle.Fill };
        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        if (title != null)
        {
            var label = SectionTitle(title);
            label.Dock = DockStyle.Top;
            card.Controls.Add(label);
        }
        return card;
    }

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Dock = DockStyle.Top,
            Padding = new Padding(0, 4, 0, 4), BackColor = Color.Transparent,
        };
        row.Controls.AddRange(controls);
        return row;
    }

    public static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Surface,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = Border,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32,
            EnableHeadersVisualStyles = false,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            Font = Body,
        };
        grid.RowTemplate.Height = 28;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Panel;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
        grid.ColumnHeadersDefaultCellStyle.Font = Label;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Panel;
        grid.DefaultCellStyle.SelectionBackColor = PrimarySelected;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        grid.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#FAFBFC");
        return grid;
    }

    /// <summary>Thêm cột; cột số căn phải (quy ước bảng số liệu).</summary>
    public static DataGridViewTextBoxColumn Column(this DataGridView grid, string name, string header, float weight = 100, bool numeric = false)
    {
        var column = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (numeric)
        {
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        grid.Columns.Add(column);
        return column;
    }

    public static string Number(decimal value) => value.ToString("0.##", Domain.Text.Vietnamese);

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy");

    public static string Date(DateTime date) => date.ToString("dd/MM/yyyy");

    public static string Time(DateTime date) => date.ToString("HH:mm");

    public static string WeekdayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ Nhật",
    };
}

/// <summary>Panel vẽ viền 1px màu Border (WinForms chỉ có viền đen mặc định).</summary>
public class BorderedPanel : Panel
{
    public BorderedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
