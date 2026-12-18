using System.Globalization;
using System.Security.Cryptography;
using HabitFlow.BLL;
using HabitFlow.Domain;
using HabitFlow.GUI.State;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

namespace HabitFlow.Web;

public enum ToastKind { Success, Error, Info }

public sealed record ToastMessage(int Id, string Text, ToastKind Kind);

public sealed record ConfirmRequest(string Title, string Message, string Confirm, bool Danger, TaskCompletionSource<bool> Answer);

/// <summary>
/// Lỗi nhập theo ô: ValidationException.Field trùng một ô đã khai báo thì hiện dưới ô đó, còn lại hiện bằng toast
/// (vai trò của Guard bên WinForms).
/// </summary>
public sealed class FormErrors(params string[] fields)
{
    private readonly Dictionary<string, string> _errors = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _fields = new(fields, StringComparer.OrdinalIgnoreCase);

    public string? this[params string[] keys] => keys.Select(k => _errors.GetValueOrDefault(k)).FirstOrDefault(m => m != null);

    public bool Any => _errors.Count > 0;

    public void Clear() => _errors.Clear();

    public void Set(string field, string message) => _errors[field] = message;

    public bool TryShow(ValidationException ex)
    {
        if (!_fields.Contains(ex.Field)) return false;
        _errors[ex.Field] = ex.Message;
        return true;
    }
}

/// <summary>
/// Trạng thái của một tab trình duyệt: phiên đăng nhập, tùy chọn, toast, hộp xác nhận. Thay cho frmMain bên WinForms.
/// </summary>
public sealed class AppState(WebServices services, ProtectedLocalStorage local, ProtectedSessionStorage tab, IJSRuntime js)
{
    private const string TokenKey = "habitflow.login";
    private byte[]? _token;
    private int _toastId;

    public WebServices Services => services;
    public UserSession? Session { get; private set; }
    public UserPreferences Prefs { get; private set; } = new();
    public DateTime Now => services.Clock.Now;
    public DateOnly Today => DateOnly.FromDateTime(Now);
    public List<ToastMessage> Toasts { get; } = [];
    public ConfirmRequest? Pending { get; private set; }

    /// <summary>Vừa đăng nhập bằng mật khẩu: layout mở trang đầu theo tùy chọn (khôi phục phiên thì giữ trang đang xem).</summary>
    public bool OpenStartPage { get; set; }

    /// <summary>Hộp thoại thói quen dùng chung (nút "Thói quen mới" ở thanh bên, Ctrl+N): null = đóng, 0 = tạo mới.</summary>
    public int? EditingHabit { get; private set; }

    /// <summary>Phiên, tùy chọn, toast, hộp thoại đổi: layout vẽ lại.</summary>
    public event Action? Changed;

    /// <summary>Dữ liệu dùng chung vừa đổi (ví dụ thêm thói quen từ thanh bên): trang đang mở nạp lại.</summary>
    public event Action? DataChanged;

    public void NotifyChanged() => Changed?.Invoke();

    public void NotifyDataChanged() => DataChanged?.Invoke();

    // ---------- Đăng nhập ----------

    /// <summary>Khôi phục phiên đã ghi nhớ (localStorage) hoặc của tab hiện tại (sessionStorage, mất khi đóng tab).</summary>
    public async Task RestoreAsync()
    {
        foreach (ProtectedBrowserStorage store in new ProtectedBrowserStorage[] { local, tab })
        {
            try
            {
                var stored = await store.GetAsync<string>(TokenKey);
                if (stored is not { Success: true, Value: { } value }) continue;
                var token = Convert.FromBase64String(value);
                if (services.Auth.RestoreLogin(token) is { } session)
                {
                    _token = token;
                    StartSession(session);
                    return;
                }
                await store.DeleteAsync(TokenKey);
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException or HabitFlowException)
            {
                // Mã hỏng, khóa máy chủ đã đổi hoặc CSDL tạm bận: coi như chưa đăng nhập.
            }
        }
    }

    /// <summary>Luôn xin mã phiên để tải lại trang không bị đăng xuất; "ghi nhớ" chỉ quyết định lưu ở localStorage hay sessionStorage.</summary>
    public async Task LoginAsync(string username, string password, bool remember)
    {
        var session = await Task.Run(() =>
        {
            var s = services.Auth.Login(username, password, true, out var token);
            _token = token;
            return s;
        });
        ProtectedBrowserStorage keep = remember ? local : tab, drop = remember ? tab : local;
        await drop.DeleteAsync(TokenKey);
        await keep.SetAsync(TokenKey, Convert.ToBase64String(_token!));
        OpenStartPage = true;
        StartSession(session);
    }

    public async Task RegisterAsync(string username, string fullName, string password, string confirm)
    {
        await Task.Run(() => services.Auth.Register(username, fullName, password, confirm));
        await LoginAsync(username, password, remember: false);
    }

    public async Task LogoutAsync()
    {
        if (_token != null)
            Run(() => services.Auth.ForgetLogin(_token));
        _token = null;
        await local.DeleteAsync(TokenKey);
        await tab.DeleteAsync(TokenKey);
        Session = null;
        Prefs = new UserPreferences();
        EditingHabit = null;
        await ApplyThemeAsync();
        Changed?.Invoke();
    }

    private void StartSession(UserSession session)
    {
        Session = session;
        Prefs = UserPreferences.Load(services.DatabasePath, session.Username);
        Changed?.Invoke();
    }

    public void UpdateSession(UserSession session)
    {
        Session = session;
        Changed?.Invoke();
    }

    // ---------- Tùy chọn ----------

    public void SavePrefs()
    {
        if (Session != null && !Prefs.Save(services.DatabasePath, Session.Username))
            Toast("Không lưu được tùy chọn (thư mục dữ liệu chỉ đọc). Thay đổi chỉ áp dụng trong phiên này.", ToastKind.Error);
        Changed?.Invoke();
    }

    public async Task ApplyThemeAsync()
    {
        try { await js.InvokeVoidAsync("hf.theme", Prefs.ColorMode, Prefs.Accent); }
        catch (JSDisconnectedException) { }
    }

    // ---------- Thông báo & xác nhận ----------

    public void Toast(string text, ToastKind kind = ToastKind.Success)
    {
        var toast = new ToastMessage(Interlocked.Increment(ref _toastId), text, kind);
        lock (Toasts) Toasts.Add(toast);
        Changed?.Invoke();
        _ = Task.Delay(kind == ToastKind.Error ? 6000 : 3500).ContinueWith(_ => Dismiss(toast.Id));
    }

    public void Dismiss(int id)
    {
        lock (Toasts) Toasts.RemoveAll(t => t.Id == id);
        Changed?.Invoke();
    }

    public Task<bool> AskAsync(string title, string message, string confirm, bool danger = false)
    {
        Pending?.Answer.TrySetResult(false);
        Pending = new ConfirmRequest(title, message, confirm, danger, new TaskCompletionSource<bool>());
        Changed?.Invoke();
        return Pending.Answer.Task;
    }

    public void Answer(bool yes)
    {
        var pending = Pending;
        Pending = null;
        Changed?.Invoke();
        pending?.Answer.TrySetResult(yes);
    }

    // Esc đóng hộp thoại trên cùng (hộp xác nhận trước, rồi tới hộp thoại mở sau cùng).
    private readonly List<Func<Task>> _modals = [];

    public void PushModal(Func<Task> close) => _modals.Add(close);

    public void PopModal(Func<Task> close) => _modals.Remove(close);

    public async Task EscapeAsync()
    {
        if (Pending != null) Answer(false);
        else if (_modals.Count > 0) await _modals[^1]();
    }

    public void OpenHabit(int? habitId)
    {
        if (Session is { IsAdmin: false })
        {
            EditingHabit = habitId ?? 0;
            Changed?.Invoke();
        }
    }

    public void CloseHabit(bool saved)
    {
        EditingHabit = null;
        Changed?.Invoke();
        if (saved) DataChanged?.Invoke();
    }

    /// <summary>Chạy một thao tác nghiệp vụ: lỗi nhập hiện tại ô, lỗi quy tắc/quyền/dữ liệu hiện toast đỏ.</summary>
    public bool Run(Action action, string? success = null, FormErrors? errors = null)
    {
        errors?.Clear();
        try
        {
            action();
            if (success != null) Toast(success);
            return true;
        }
        catch (HabitFlowException ex)
        {
            if (!(ex is ValidationException validation && errors?.TryShow(validation) == true))
                Toast(ex.Message, ToastKind.Error);
            return false;
        }
    }

    // ---------- Nhập số ----------

    /// <summary>Đọc số kiểu Việt Nam (12,5) hoặc kiểu máy (12.5).</summary>
    public static bool TryNumber(string? text, out decimal value) =>
        decimal.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value);

    public static bool ReadNumber(string? text, string field, string what, FormErrors errors, out decimal value)
    {
        if (TryNumber(text, out value)) return true;
        errors.Set(field, $"{what} phải là số (ví dụ 12 hoặc 12,5).");
        return false;
    }
}
