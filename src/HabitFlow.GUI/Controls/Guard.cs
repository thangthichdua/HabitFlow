using HabitFlow.Domain;

namespace HabitFlow.GUI.Controls;

/// <summary>
/// Bắt ngoại lệ nghiệp vụ ở tầng giao diện: lỗi nhập (ValidationException.Field) hiện ngay dưới đúng ô;
/// lỗi quy tắc, quyền, dữ liệu hiện bằng toast đỏ; thành công hiện toast xanh. Lỗi lập trình để bộ bắt lỗi toàn cục xử lý.
/// </summary>
public sealed class Guard(Control owner)
{
    private readonly Dictionary<string, Field> _fields = new(StringComparer.OrdinalIgnoreCase);

    private Form? Host => owner.TopLevelControl as Form ?? owner.FindForm();

    public Guard Field(string name, Field field)
    {
        _fields[name] = field;
        return this;
    }

    public void Clear()
    {
        foreach (var field in _fields.Values)
            field.Error = null;
    }

    public bool Run(Action action, string? success = null)
    {
        Clear();
        try
        {
            action();
            if (success != null)
                Toast.Show(Host, success);
            return true;
        }
        catch (HabitFlowException ex)
        {
            Report(ex);
            return false;
        }
    }

    /// <summary>Chạy việc nặng (xuất tệp, kích hoạt mục tiêu…) ở luồng nền, nút hiện vòng xoay trong lúc chờ.</summary>
    public async Task<bool> RunAsync(AppButton? button, Action work, string? success = null)
    {
        Clear();
        if (button != null)
            button.Busy = true;
        try
        {
            await Task.Run(work);
            if (success != null)
                Toast.Show(Host, success);
            return true;
        }
        catch (HabitFlowException ex)
        {
            Report(ex);
            return false;
        }
        finally
        {
            if (button is { IsDisposed: false })
                button.Busy = false;
        }
    }

    public void Report(HabitFlowException ex)
    {
        if (ex is ValidationException validation && _fields.TryGetValue(validation.Field, out var field))
        {
            field.Error = ex.Message;
            field.FocusInput();
            return;
        }
        Toast.Show(Host, ex.Message, ToastKind.Error);
    }

    public void Fail(string message) => Toast.Show(Host, message, ToastKind.Error);

    public void Info(string message) => Toast.Show(Host, message, ToastKind.Info);

    public void Done(string message) => Toast.Show(Host, message);
}
