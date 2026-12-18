using HabitFlow.BLL;
using Microsoft.AspNetCore.Components;

namespace HabitFlow.Web.Components;

/// <summary>
/// Trang trong vùng nội dung (vai trò Pages/Page.cs bên WinForms): nạp dữ liệu qua Service của BLL khi mở và khi
/// dữ liệu dùng chung đổi; trang của thành viên thì Admin bị chuyển về trang Tài khoản và ngược lại.
/// </summary>
public abstract class PageBase : ComponentBase, IDisposable
{
    [Inject] protected AppState App { get; set; } = null!;
    [Inject] protected NavigationManager Nav { get; set; } = null!;

    protected WebServices Services => App.Services;
    protected UserSession Session => App.Session!;
    protected DateTime Now => App.Now;
    protected DateOnly Today => App.Today;

    /// <summary>true: chỉ Admin; false: chỉ thành viên; null: cả hai.</summary>
    protected virtual bool? ForAdmin => false;

    protected bool Ready { get; private set; }

    protected override void OnInitialized()
    {
        if (ForAdmin is { } admin && admin != Session.IsAdmin)
        {
            Nav.NavigateTo(Session.IsAdmin ? "accounts" : "", replace: true);
            return;
        }
        App.DataChanged += OnDataChanged;
        Reload();
    }

    /// <summary>Nạp lại dữ liệu; lỗi (CSDL bận…) hiện toast và giữ dữ liệu cũ.</summary>
    protected void Reload()
    {
        if (App.Run(Load)) Ready = true;
    }

    protected abstract void Load();

    private void OnDataChanged() => InvokeAsync(() =>
    {
        Reload();
        StateHasChanged();
    });

    protected bool Run(Action action, string? success = null, FormErrors? errors = null) => App.Run(action, success, errors);

    public virtual void Dispose() => App.DataChanged -= OnDataChanged;
}
