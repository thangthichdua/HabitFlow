using System.Globalization;
using HabitFlow.Domain;
using HabitFlow.Web;
using HabitFlow.Web.Components;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Text.Vietnamese;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
// Composition Root dùng chung cho mọi người truy cập; Service của BLL không giữ trạng thái nên an toàn khi dùng đồng thời.
builder.Services.AddSingleton(_ => new WebServices(
    Path.GetFullPath(builder.Configuration["Database:Path"] ?? "Data/habitflow.db", AppContext.BaseDirectory),
    Math.Clamp(builder.Configuration.GetValue("Reminder:PollSeconds", 60), 5, 3600)));
// Mỗi tab trình duyệt (một circuit) có phiên đăng nhập, tùy chọn và thông báo riêng.
builder.Services.AddScoped<AppState>();

var app = builder.Build();
app.Services.GetRequiredService<WebServices>(); // tạo CSDL + dữ liệu mẫu ngay khi khởi động, lỗi thì dừng sớm

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
