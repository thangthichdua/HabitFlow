using HabitFlow.Domain;

namespace HabitFlow.GUI.Ui;

/// <summary>
/// Bắt ngoại lệ nghiệp vụ tại tầng giao diện: lỗi nhập liệu gắn đỏ vào đúng ô (theo ValidationException.Field),
/// lỗi quy tắc / quyền / dữ liệu hiện hộp thoại tiếng Việt. Lỗi lập trình để bộ bắt lỗi toàn cục xử lý.
/// </summary>
public sealed class Guard(Form owner)
{
    private readonly ErrorProvider _errors = new() { BlinkStyle = ErrorBlinkStyle.NeverBlink };
    private readonly Dictionary<string, Control> _fields = new(StringComparer.OrdinalIgnoreCase);

    public Guard Field(string name, Control control)
    {
        _fields[name] = control;
        return this;
    }

    public void Clear()
    {
        foreach (var control in _fields.Values)
            _errors.SetError(control, "");
    }

    public bool Run(Action action, string? success = null)
    {
        Clear();
        try
        {
            owner.Cursor = Cursors.WaitCursor;
            action();
            if (success != null)
                MessageBox.Show(owner, success, "HabitFlow", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
        catch (ValidationException ex) when (_fields.TryGetValue(ex.Field, out var control))
        {
            _errors.SetIconPadding(control, 2);
            _errors.SetError(control, ex.Message);
            control.Focus();
            Show(ex.Message, MessageBoxIcon.Warning);
        }
        catch (ValidationException ex) { Show(ex.Message, MessageBoxIcon.Warning); }
        catch (BusinessRuleException ex) { Show(ex.Message, MessageBoxIcon.Warning); }
        catch (AuthorizationException ex) { Show(ex.Message, MessageBoxIcon.Stop); }
        catch (DataAccessException ex) { Show(ex.Message, MessageBoxIcon.Error); }
        finally { owner.Cursor = Cursors.Default; }
        return false;
    }

    public void Show(string message, MessageBoxIcon icon) =>
        MessageBox.Show(owner, message, "HabitFlow", MessageBoxButtons.OK, icon);

    public bool Confirm(string message) =>
        MessageBox.Show(owner, message, "HabitFlow", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
}
