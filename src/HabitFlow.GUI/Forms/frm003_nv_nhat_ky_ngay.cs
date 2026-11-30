using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Ui;

namespace HabitFlow.GUI.Forms;

/// <summary>
/// F4.1 / UC05 – Master–Detail: trái là danh sách nhật ký, phải là các lượt của nhật ký đang chọn.
/// Chỉ nhật ký hôm nay được ghi; lượt chưa đạt của 2 ngày trước hiện ở dòng "Ghi bù" (BR04).
/// </summary>
public sealed class frm003_nv_nhat_ky_ngay : ChildForm
{
    private readonly DataGridView _journals = Theme.Grid();
    private readonly DataGridView _rows = Theme.Grid();
    private readonly Label _title = Theme.SectionTitle("");
    private readonly TextBox _note = Theme.TextBox(600);
    private readonly Label _hint = Theme.Hint($"Chỉ nhật ký hôm nay được ghi; lượt chưa đạt của {HabitOccurrence.CatchUpDays} ngày trước hiện ở dạng ghi bù (không có thưởng).");
    private readonly Label _summary = new() { AutoSize = true, Font = Theme.Label, ForeColor = Theme.Ink, Margin = new Padding(0, 8, 16, 0) };
    private readonly Button _save;
    private JournalView? _view;
    private bool _loading;

    public frm003_nv_nhat_ky_ngay(AppServices services, frmMain shell) : base(services, shell)
    {
        Guard.Field("Note", _note);
        _journals.Column("Date", "Ngày", 150);
        _journals.Column("Count", "Số mục", 60, numeric: true);
        _journals.Column("Rate", "% đạt", 60, numeric: true);
        _journals.SelectionChanged += (_, _) => { if (!_loading) ShowSelected(); };

        _rows.ReadOnly = false;
        _rows.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _rows.EditMode = DataGridViewEditMode.EditOnEnter;
        _rows.Column("DueDate", "Ngày lượt", 110);
        _rows.Column("Time", "Giờ", 50, numeric: true);
        _rows.Column("Habit", "Thói quen", 110);
        _rows.Column("Category", "Danh mục", 90);
        _rows.Column("Target", "Mục tiêu", 60, numeric: true);
        var actual = _rows.Column("Actual", "Thực tế", 70, numeric: true);
        _rows.Column("Unit", "Đơn vị", 60);
        _rows.Column("Status", "Trạng thái", 80);
        _rows.Column("Bonus", "Thưởng", 55, numeric: true);
        foreach (DataGridViewColumn column in _rows.Columns)
            column.ReadOnly = column != actual;
        _rows.CellValidating += ValidateActual;
        _rows.CellEndEdit += (_, e) => _rows.Rows[e.RowIndex].ErrorText = "";

        _save = Theme.PrimaryButton("Lưu nhật ký", (_, _) => Save());

        var left = new Panel { Dock = DockStyle.Left, Width = 330, Padding = new Padding(0, 0, 12, 0) };
        left.Controls.Add(_journals);
        left.Controls.Add(Theme.SectionTitle("NHẬT KÝ").Also(l => l.Dock = DockStyle.Top));

        var noteRow = Theme.Row(Theme.FieldLabel("Ghi chú"), _note);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 8, 0, 0) };
        footer.Controls.AddRange([_summary, _save]);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.AddRange([_rows, footer, _hint.Also(h => h.Dock = DockStyle.Top), noteRow, _title.Also(t => t.Dock = DockStyle.Top)]);

        Controls.Add(right);
        Controls.Add(left);
        Controls.Add(Theme.Heading("Nhật ký ngày").Also(l => l.Dock = DockStyle.Top));
    }

    private DateOnly Today => DateOnly.FromDateTime(Services.Clock.Now);

    public override void Reload()
    {
        IReadOnlyList<JournalSummary> list = [];
        if (!Guard.Run(() => list = Services.Journals.List(Session)))
            return;
        _loading = true;
        _journals.Rows.Clear();
        var today = Today;
        if (list.All(j => j.JournalDate != today))
            _journals.Rows.Add($"{Theme.Date(today)} (hôm nay)", 0, "–").Also(i => _journals.Rows[i].Tag = today);
        foreach (var j in list.OrderByDescending(j => j.JournalDate))
        {
            var label = j.JournalDate == today ? $"{Theme.Date(today)} (hôm nay)" : Theme.Date(j.JournalDate);
            var rate = j.EntryCount == 0 ? "–" : Theme.Number(Math.Round(100m * j.DoneCount / j.EntryCount, 0, MidpointRounding.AwayFromZero));
            var index = _journals.Rows.Add(label, j.EntryCount, rate);
            _journals.Rows[index].Tag = j.JournalDate;
        }
        _journals.ClearSelection();
        _journals.Rows[0].Selected = true;
        _journals.CurrentCell = _journals.Rows[0].Cells[0];
        _loading = false;
        ShowSelected();
    }

    private void ShowSelected()
    {
        if (_journals.CurrentRow?.Tag is not DateOnly date)
            return;
        JournalView view = null!;
        if (!Guard.Run(() => view = date == Today ? Services.Journals.GetToday(Session) : Services.Journals.GetJournal(Session, date)))
            return;
        _view = view;
        _title.Text = view.Editable ? $"Nhật ký {Theme.Date(view.Date)} – hôm nay (được ghi)" : $"Nhật ký {Theme.Date(view.Date)} – chỉ xem";
        _note.Text = view.Note ?? "";
        _note.ReadOnly = !view.Editable;
        _save.Visible = _hint.Visible = view.Editable;
        _rows.Columns["Actual"]!.ReadOnly = !view.Editable;

        _rows.Rows.Clear();
        foreach (var row in view.Rows.OrderBy(r => r.Record.Occurrence.DueAt))
        {
            var o = row.Record.Occurrence;
            var value = view.Editable ? o.ActualValue : row.EnteredValue;
            var index = _rows.Rows.Add(
                row.IsCatchUp ? $"{Theme.Date(o.DueAt)} • Ghi bù" : Theme.Date(o.DueAt),
                Theme.Time(o.DueAt), row.Record.HabitName, row.Record.CategoryName, Theme.Number(o.TargetSnapshot),
                value is { } v ? Theme.Number(v) : "", row.Record.Unit, o.Status.ToVietnamese(), o.BonusPoints);
            var gridRow = _rows.Rows[index];
            gridRow.Tag = o.Id;
            if (row.IsCatchUp)
                gridRow.DefaultCellStyle.BackColor = Theme.WarningSoft;
            if (view.Editable)
                gridRow.Cells["Actual"].Style.BackColor = Theme.PrimarySelected;
            gridRow.Cells["Status"].Style.ForeColor = o.Status switch
            {
                OccurrenceStatus.Done => Theme.Success,
                OccurrenceStatus.Missed => Theme.Danger,
                _ => Theme.Muted,
            };
        }
        _summary.Text = $"Hoàn thành {view.Stats.Done}/{view.Stats.Due} lượt đã đến hạn ({view.Stats.RateText}) • Điểm thưởng: {view.Stats.BonusPoints}";
        if (view.Editable && view.Rows.Count == 0)
            _summary.Text = "Hôm nay không có lượt nào cần ghi.";
    }

    private static bool TryParse(string? text, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        var normalized = text.Trim().Replace('.', ',');
        if (decimal.TryParse(normalized, System.Globalization.NumberStyles.Number, Domain.Text.Vietnamese, out var parsed) && parsed >= 0)
        {
            value = parsed;
            return true;
        }
        return false;
    }

    private void ValidateActual(object? sender, DataGridViewCellValidatingEventArgs e)
    {
        if (_rows.Columns[e.ColumnIndex].Name != "Actual" || _rows.Columns[e.ColumnIndex].ReadOnly)
            return;
        if (!TryParse(e.FormattedValue?.ToString(), out _))
        {
            _rows.Rows[e.RowIndex].ErrorText = "Thực tế phải là số không âm (ví dụ 12,5).";
            e.Cancel = true;
        }
    }

    private void Save()
    {
        if (_view is not { Editable: true })
            return;
        _rows.EndEdit();
        var entries = new List<JournalEntryInput>();
        foreach (DataGridViewRow row in _rows.Rows)
        {
            if (!TryParse(row.Cells["Actual"].Value?.ToString(), out var value))
            {
                row.ErrorText = "Thực tế phải là số không âm.";
                Guard.Show($"Giá trị thực tế ở dòng \"{row.Cells["Habit"].Value}\" không hợp lệ.", MessageBoxIcon.Warning);
                return;
            }
            if (value is { } v && row.Tag is int id)
                entries.Add(new JournalEntryInput(id, v));
        }
        if (Guard.Run(() => Services.Journals.SaveToday(Session, _note.Text, entries), "Đã lưu nhật ký hôm nay."))
        {
            Reload();
            Shell.UpdateStatus();
        }
    }
}
