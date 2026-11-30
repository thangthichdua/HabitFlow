using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.Controls;
using HabitFlow.GUI.Design;
using HabitFlow.GUI.Pages;
using HabitFlow.GUI.Views;

namespace HabitFlow.GUI.Dialogs;

/// <summary>
/// F3 – soạn mục tiêu (kế hoạch): tên, mô tả, thời hạn, ưu tiên, các thói quen kèm lịch. Xem trước số lượt và cảnh báo
/// trùng giờ ngay khi sửa (BR02). Nút theo máy trạng thái BR08: Nháp → Kích hoạt (UC03) → Lưu thay đổi (UC04) → Hoàn tất / Hủy.
/// </summary>
public sealed class dlg003_muc_tieu : ModalForm
{
    private readonly AppServices _services;
    private readonly frmMain _shell;
    private readonly Guard _guard;
    private readonly Plan? _plan;
    private readonly Dictionary<int, Habit> _habits;
    private readonly Dictionary<int, HabitCategory> _categories;
    private readonly List<PlanHabitInput> _items = [];
    private readonly TextField _name = new("Tên mục tiêu", "vd. Khỏe hơn trước Tết");
    private readonly TextField _note = new("Mô tả", "Bạn muốn đạt được điều gì?", lines: 2);
    private readonly DateField _start = new("Bắt đầu");
    private readonly DateField _end = new("Hạn chót");
    private readonly Segmented _priority = new("Thấp", "Trung bình", "Cao");
    private readonly Stack _list = new() { BackColor = Theme.Surface, Gap = Theme.S(6) };
    private readonly Banner _preview = new("");
    private readonly Banner _conflict = new("", warning: true);
    private readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 450 };
    private readonly bool _editable;

    public dlg003_muc_tieu(AppServices services, frmMain shell, int? planId)
        : base(planId is null ? "Mục tiêu mới" : "Mục tiêu", null, 780, 860)
    {
        _services = services;
        _shell = shell;
        var session = shell.Session;
        _plan = planId is int id ? services.Plans.Get(session, id) : null;
        _habits = services.Habits.List(session).ToDictionary(h => h.Id);
        _categories = services.Categories.List(session).ToDictionary(c => c.Category.Id, c => c.Category);
        _guard = new Guard(this).Field("Name", _name).Field("Note", _note).Field("StartDate", _start).Field("EndDate", _end).Field("PlanId", _name);
        _editable = _plan is null || _plan.Status is PlanStatus.Draft or PlanStatus.Active;
        Disposed += (_, _) => _previewTimer.Dispose();

        var today = DateOnly.FromDateTime(services.Clock.Now);
        _name.Text = _plan?.Name ?? "";
        _note.Text = _plan?.Note ?? "";
        _start.Value = _plan?.StartDate ?? today;
        _end.Value = _plan?.EndDate ?? today.AddDays(29);
        _priority.SelectedIndex = (int)(_plan?.Priority ?? PlanPriority.Medium);
        if (_plan != null)
            _items.AddRange(PlanService.ToInput(_plan).Habits);

        var status = _plan?.Status;
        Content.Add(new Banner(status switch
        {
            null => "Mục tiêu mới ở dạng nháp. Thêm thói quen, đặt lịch, rồi bấm Kích hoạt để hệ thống sinh lịch thực hiện.",
            PlanStatus.Draft => "Nháp: chưa sinh lịch. Kích hoạt khi đã sẵn sàng; sau khi kích hoạt không đổi được thời hạn.",
            PlanStatus.Active => "Đang chạy: thay đổi áp dụng từ bây giờ; lượt đã ghi và lượt quá khứ được giữ nguyên (BR07).",
            PlanStatus.Completed => "Đã hoàn tất: chỉ xem. Vẫn có thể ghi bù các lượt còn trong hạn 2 ngày.",
            _ => "Đã hủy: chỉ xem. Lịch sử trước thời điểm hủy được giữ nguyên.",
        }, warning: status is PlanStatus.Cancelled));
        Content.Add(new SectionLabel("THÔNG TIN"));
        Content.Add(_name);
        Content.Add(_note);
        var priorityBox = new Panel { Height = Theme.S(80), BackColor = Theme.Surface };
        var priorityLabel = new Label { Text = "Mức ưu tiên", Font = Theme.SmallStrong, ForeColor = Theme.Text2, AutoSize = true, BackColor = Theme.Surface, UseMnemonic = false };
        priorityBox.Controls.AddRange([priorityLabel, _priority]);
        _priority.Location = new Point(0, Theme.S(22));
        Content.Add(new HRow(1, 1, 1.25f).Add(_start, _end, priorityBox));

        var addHabit = new AppButton("Thêm thói quen", ButtonKind.Soft, Icons.Add, compact: true);
        addHabit.Click += (_, _) => EditItem(null);
        var listHeader = new Panel { Height = Theme.S(40), BackColor = Theme.Surface };
        var listLabel = new SectionLabel("THÓI QUEN & LỊCH") { Dock = DockStyle.Fill };
        addHabit.Dock = DockStyle.Right;
        listHeader.Controls.AddRange([listLabel, addHabit]);
        addHabit.Visible = _editable;
        Content.Add(listHeader);
        Content.Add(_list);
        Content.Add(_conflict);
        Content.Add(_preview);

        foreach (var field in new Control[] { _name.Input, _note.Input })
            field.TextChanged += (_, _) => SchedulePreview();
        _start.ValueChanged += (_, _) => SchedulePreview();
        _end.ValueChanged += (_, _) => SchedulePreview();
        _previewTimer.Tick += (_, _) => { _previewTimer.Stop(); RefreshPreview(); };

        if (!_editable)
        {
            _name.ReadOnly = _note.ReadOnly = true;
            _start.ReadOnly = _end.ReadOnly = true;
            _priority.Enabled = false;
        }
        else if (status == PlanStatus.Active)
            _start.ReadOnly = _end.ReadOnly = true;

        BuildFooter(status);
        RenderItems();
        Shown += (_, _) => { if (_editable) _name.FocusInput(); };
    }

    private void BuildFooter(PlanStatus? status)
    {
        if (status is null or PlanStatus.Draft)
        {
            var activate = AddFooter(new AppButton("Kích hoạt", ButtonKind.Primary, Icons.Lightning));
            activate.Click += async (_, _) => await ActivateAsync(activate);
            var draft = AddFooter(new AppButton("Lưu nháp", ButtonKind.Secondary));
            draft.Click += async (_, _) => { if (await SaveDraftAsync(draft) is not null) Finish("Đã lưu mục tiêu nháp"); };
        }
        else if (status == PlanStatus.Active)
        {
            var save = AddFooter(new AppButton("Lưu thay đổi", ButtonKind.Primary, Icons.Check));
            save.Click += async (_, _) => await UpdateActiveAsync(save);
            var complete = AddFooter(new AppButton("Hoàn tất mục tiêu", ButtonKind.Secondary, Icons.Flag));
            complete.Click += (_, _) => ClosePlan(complete: true);
        }
        else
        {
            var close = AddFooter(new AppButton("Đóng", ButtonKind.Primary));
            close.Click += (_, _) => Close();
        }
        if (_plan is { Status: PlanStatus.Draft or PlanStatus.Active })
        {
            var cancel = AddFooterLeft(new AppButton("Hủy mục tiêu", ButtonKind.Ghost, Icons.Close));
            cancel.ForeColor = Theme.Danger;
            cancel.Click += (_, _) => ClosePlan(complete: false);
        }
        if (status is not (PlanStatus.Completed or PlanStatus.Cancelled))
        {
            var cancelEdit = AddFooter(new AppButton("Hủy bỏ", ButtonKind.Ghost));
            cancelEdit.Click += (_, _) => Close();
            CancelButton = cancelEdit;
        }
    }

    private PlanInput Input() => new(_plan?.Id, _name.Text, _start.Value, _end.Value, _note.Text, _items.ToList(), (PlanPriority)_priority.SelectedIndex);

    private void SchedulePreview()
    {
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void RefreshPreview()
    {
        _conflict.Visible = false;
        if (!_editable || _items.Count == 0)
        {
            _preview.Visible = _editable;
            _preview.Text = "Chưa có thói quen nào. Bấm \"Thêm thói quen\" để chọn thói quen và đặt lịch.";
            return;
        }
        try
        {
            var preview = _services.Plans.Preview(_shell.Session, Input());
            _preview.Visible = true;
            var first = string.Join(", ", preview.FirstOccurrences.Take(3).Select(d => d.ToString("dd/MM HH:mm")));
            _preview.Text = preview.OccurrenceCount == 0
                ? "Không có lượt nào rơi vào thời hạn đã chọn (từ hôm nay)."
                : $"Sẽ có {preview.OccurrenceCount} lượt từ hôm nay đến {_end.Value:dd/MM/yyyy} · lượt đầu: {first}{(preview.OccurrenceCount > 3 ? "…" : "")}";
            if (preview.ConflictMessage is { } message)
            {
                _conflict.Text = $"Trùng khung giờ (BR02): {message} Hãy đổi giờ hoặc lịch lặp trước khi kích hoạt.";
                _conflict.Visible = true;
            }
        }
        catch (HabitFlowException ex)
        {
            _preview.Visible = true;
            _preview.Text = "Chưa xem trước được: " + ex.Message;
        }
    }

    private void RenderItems()
    {
        foreach (Control c in _list.Controls.Cast<Control>().ToList())
            c.Dispose();
        foreach (var input in _items)
        {
            var row = _list.Add(new ItemRow(input, _habits.GetValueOrDefault(input.HabitId), _categories, _services.Rules, _editable));
            var habitId = input.HabitId;
            row.Action += (_, action) => BeginInvoke(() =>
            {
                if (action == "remove")
                {
                    _items.RemoveAll(i => i.HabitId == habitId);
                    RenderItems();
                }
                else
                    EditItem(habitId);
            });
        }
        SchedulePreview();
        RefreshPreview();
    }

    private void EditItem(int? habitId)
    {
        if (!_editable)
            return;
        var existing = _items.FirstOrDefault(i => i.HabitId == habitId);
        var available = _habits.Values.Where(h => !h.IsArchived && (h.Id == habitId || _items.All(i => i.HabitId != h.Id)))
            .OrderBy(h => h.Name, StringComparer.Create(Domain.Text.Vietnamese, true)).ToList();
        if (available.Count == 0)
        {
            _guard.Info("Mọi thói quen đã có trong mục tiêu. Tạo thêm thói quen ở trang Thói quen.");
            return;
        }
        using var dialog = new dlg005_lich_thoi_quen(available, _categories, existing, _shell.Prefs.DefaultReminderMinutes,
            _start.Value, _end.Value);
        if (dialog.ShowModal(this) != DialogResult.OK || dialog.Result is not { } result)
            return;
        var index = _items.FindIndex(i => i.HabitId == (habitId ?? result.HabitId));
        if (index >= 0)
            _items[index] = result;
        else
            _items.Add(result);
        if (habitId != null && habitId != result.HabitId)
            _items.RemoveAll(i => i.HabitId == habitId);
        RenderItems();
    }

    private async Task<int?> SaveDraftAsync(AppButton button)
    {
        var input = Input();
        int? id = null;
        return await _guard.RunAsync(button, () => id = _services.Plans.SaveDraft(_shell.Session, input)) ? id : null;
    }

    private async Task ActivateAsync(AppButton button)
    {
        if (_items.Count == 0)
        {
            _guard.Fail("Mục tiêu phải có ít nhất một thói quen trước khi kích hoạt.");
            return;
        }
        if (!ConfirmDialog.Ask(this, "Kích hoạt mục tiêu?", "Hệ thống sẽ sinh lịch thực hiện từ hôm nay đến hạn chót. Sau khi kích hoạt, thời hạn không đổi được nữa.", "Kích hoạt"))
            return;
        if (await SaveDraftAsync(button) is not int id)
            return;
        // Bản nháp đã được lưu kể cả khi kích hoạt bị từ chối (ví dụ trùng lịch).
        if (await _guard.RunAsync(button, () => _services.Plans.Activate(_shell.Session, id)))
            Finish("Đã kích hoạt mục tiêu và sinh lịch thực hiện");
        else
            _shell.RefreshCurrent();
    }

    private async Task UpdateActiveAsync(AppButton button)
    {
        var input = Input();
        if (await _guard.RunAsync(button, () => _services.Plans.UpdateActive(_shell.Session, input)))
            Finish("Đã cập nhật mục tiêu; lịch tương lai đã được sinh lại");
    }

    private void ClosePlan(bool complete)
    {
        if (_plan is null)
            return;
        var ok = complete
            ? ConfirmDialog.Ask(this, "Hoàn tất mục tiêu?", "Các lượt tương lai chưa ghi sẽ được xóa; lịch sử giữ nguyên.", "Hoàn tất")
            : ConfirmDialog.Ask(this, "Hủy mục tiêu?", "Các lượt tương lai chưa ghi sẽ bị xóa, lịch sử giữ nguyên. Thao tác này không hoàn tác được.", "Hủy mục tiêu", danger: true);
        if (ok && _guard.Run(() => { if (complete) _services.Plans.Complete(_shell.Session, _plan.Id); else _services.Plans.Cancel(_shell.Session, _plan.Id); }))
            Finish(complete ? "Đã hoàn tất mục tiêu" : "Đã hủy mục tiêu");
    }

    private void Finish(string message)
    {
        Toast.Show(_shell, message);
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>Một thói quen trong mục tiêu kèm tóm tắt lịch; nút sửa / bỏ khi rê chuột.</summary>
    private sealed class ItemRow : PaintedControl
    {
        private readonly PlanHabitInput _input;
        private readonly Habit? _habit;
        private readonly Color _color;
        private readonly string _summary;
        private readonly bool _editable;
        private Rectangle _edit, _remove;
        private string? _hover;

        public ItemRow(PlanHabitInput input, Habit? habit, IReadOnlyDictionary<int, HabitCategory> categories, RecurrenceRuleFactory rules, bool editable)
        {
            (_input, _habit, _editable) = (input, habit, editable);
            _color = habit != null && categories.TryGetValue(habit.CategoryId, out var c) ? Theme.ColorOf(c.Color) : Theme.Primary;
            string frequency;
            try { frequency = ReportService.Frequency(rules.Create(input.Recurrence)); }
            catch (HabitFlowException) { frequency = input.Recurrence.Kind; }
            var end = input.StartTime.AddMinutes(input.DurationMinutes);
            _summary = (input.ScheduleStartDate is { } start ? $"Từ {start:dd/MM/yyyy} · " : "") +
                       $"{frequency} · {input.StartTime:HH:mm}–{end:HH:mm} · {Format.Number(input.TargetValue)} {habit?.Unit}" +
                       (input.ReminderMinutesBefore is { } r ? $" · nhắc trước {r}′" : "");
            Height = Theme.S(60);
            Cursor = editable ? Cursors.Hand : Cursors.Default;
        }

        public event EventHandler<string>? Action;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            var box = new RectangleF(0, 0, Width, Height);
            Draw.Fill(g, box, Theme.S(12), Hovered && _editable ? Theme.SurfaceAlt : Theme.Surface);
            Draw.Stroke(g, box, Theme.S(12), Theme.Border);
            var bubble = new Rectangle(Theme.S(12), (Height - Theme.S(38)) / 2, Theme.S(38), Theme.S(38));
            Draw.Fill(g, bubble, Theme.S(11), Draw.Tint(_color, 0.86));
            Draw.Glyph(g, HabitIcons.Emoji(_habit?.Icon), Theme.Emoji(11.25f), _color, bubble);
            var x = bubble.Right + Theme.S(12);
            var right = Width - (_editable ? Theme.S(88) : Theme.S(12));
            Draw.Text(g, _habit?.Name ?? $"Thói quen #{_input.HabitId}", Theme.BodyStrong, Theme.Text, new Rectangle(x, Theme.S(10), right - x, Theme.S(20)));
            Draw.Text(g, _summary, Theme.Small, Theme.Text2, new Rectangle(x, Theme.S(30), right - x, Theme.S(18)));
            if (!_editable)
                return;
            _remove = new Rectangle(Width - Theme.S(44), (Height - Theme.S(32)) / 2, Theme.S(32), Theme.S(32));
            _edit = new Rectangle(_remove.X - Theme.S(36), _remove.Y, Theme.S(32), Theme.S(32));
            foreach (var (key, r, glyph) in new[] { ("edit", _edit, Icons.Edit), ("remove", _remove, Icons.Delete) })
            {
                if (_hover == key)
                    Draw.Fill(g, r, Theme.S(8), Theme.Hover);
                Draw.Glyph(g, glyph, Theme.Icon(9.75f), key == "remove" && _hover == key ? Theme.Danger : Theme.Text2, r);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hover = _edit.Contains(e.Location) ? "edit" : _remove.Contains(e.Location) ? "remove" : null;
            if (hover != _hover) { _hover = hover; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (_editable)
                Action?.Invoke(this, _hover ?? "edit");
        }
    }
}

/// <summary>Chọn một thói quen và đặt lịch cho nó trong mục tiêu đang soạn.</summary>
public sealed class dlg005_lich_thoi_quen : ModalForm
{
    private readonly SelectField _habit = new("Thói quen");
    private readonly ScheduleEditor _schedule = new();
    private readonly Guard _guard;
    private readonly IReadOnlyList<Habit> _habits;

    public dlg005_lich_thoi_quen(IReadOnlyList<Habit> habits, IReadOnlyDictionary<int, HabitCategory> categories,
        PlanHabitInput? existing, int defaultReminder, DateOnly planStart, DateOnly planEnd)
        : base(existing is null ? "Thêm thói quen vào mục tiêu" : "Sửa lịch thói quen", "Chọn tần suất, giờ thực hiện và mục tiêu cho mỗi lượt.", 620, 640)
    {
        _habits = habits;
        _guard = _schedule.Bind(new Guard(this));
        _habit.SetItems(habits.Select(h => new Choice(h.Id, h.Name, categories.TryGetValue(h.CategoryId, out var c) ? Theme.ColorOf(c.Color) : null)), existing?.HabitId);
        Content.Add(_habit);
        Content.Add(new SectionLabel("LỊCH THỰC HIỆN"));
        Content.Add(_schedule);
        var current = habits.FirstOrDefault(h => h.Id == _habit.SelectedId);
        _schedule.Load(existing, current?.DefaultTarget ?? 1, defaultReminder, planStart, planEnd);
        _habit.SelectionChanged += (_, _) =>
        {
            if (existing is null && habits.FirstOrDefault(h => h.Id == _habit.SelectedId) is { } h)
                _schedule.Load(null, h.DefaultTarget, defaultReminder, planStart, planEnd);
        };
        var ok = AddFooter(new AppButton(existing is null ? "Thêm vào mục tiêu" : "Cập nhật lịch", ButtonKind.Primary, Icons.Check));
        ok.Click += (_, _) =>
        {
            if (_habit.SelectedId is not int id)
            {
                _habit.Error = "Hãy chọn thói quen.";
                return;
            }
            if (_schedule.Read(id, _guard) is { } input)
            {
                Result = input;
                DialogResult = DialogResult.OK;
                Close();
            }
        };
        var cancel = AddFooter(new AppButton("Hủy"));
        cancel.Click += (_, _) => Close();
        CancelButton = cancel;
    }

    public PlanHabitInput? Result { get; private set; }
}
