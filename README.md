# HabitFlow

Hệ thống quản lý mục tiêu và thói quen cá nhân (Habit Tracker): xây dựng thói quen, tổ chức thành mục tiêu có thời hạn với lịch lặp tùy chỉnh,
ghi nhận kết quả bằng một chạm, xem lịch ngày/tuần/tháng, nhắc trước giờ thực hiện, thống kê và xuất báo cáo Excel/PDF.

Bài tập lớn học phần Lập trình hướng đối tượng (MI4090), đề tài Xây dựng Hệ thống Thông tin Quản lý.

Sản phẩm chính là **bản web** (`src/HabitFlow.Web`, Blazor Server). Bản WinForms (`src/HabitFlow.GUI`) dùng chung BLL/DAL/Domain, được giữ lại
để minh chứng việc thay đổi giao diện không yêu cầu sửa tầng nghiệp vụ.

## Chạy ứng dụng

### Cách 1 – Gói đã đóng gói (không cần cài .NET)

Gói thực thi không lưu trong kho mã nguồn: sử dụng thư mục `chay-ngay/HabitFlow-Web` trong hồ sơ nộp, hoặc tự tạo `HabitFlow-Web-win-x64.zip` theo
mục [Đóng gói](#đóng-gói) rồi giải nén.

Bấm đúp `ChayUngDung.bat`. Trình duyệt tự mở `http://localhost:5225`; đóng cửa sổ "HabitFlow Web" trên
taskbar để tắt. Yêu cầu Windows 10/11 64-bit.

### Cách 2 – Từ mã nguồn

Yêu cầu Windows 10/11, .NET SDK 10. Bấm đúp `ChayHabitFlowWeb.bat`, hoặc:

```powershell
dotnet run --project src/HabitFlow.Web --launch-profile http
```

rồi mở `http://localhost:5225`.

### Tài khoản mẫu

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `anna` | `Anna@123` | Thành viên – dữ liệu demo chính |
| `binh` | `Binh@123` | Thành viên – chứng minh dữ liệu tách theo người dùng |
| `admin` | `Admin@123` | Quản trị viên – chỉ quản lý tài khoản |

### Cơ sở dữ liệu và cấu hình

- Lần chạy đầu, ứng dụng tự tạo CSDL SQLite `Data/habitflow.db` cạnh tệp chạy và nạp 643 bản ghi mẫu, lấy **hôm nay** làm mốc.
  Tệp CSDL của phiên bản cũ được nâng cấp tại chỗ.
- Nạp lại dữ liệu mẫu từ đầu: tắt ứng dụng, xóa `habitflow.db` rồi chạy lại (mọi dữ liệu đã nhập sẽ mất).
- `appsettings.json` (mẫu: `appsettings.example.json`): `Database:Path` là đường dẫn CSDL, `Reminder:PollSeconds` là số giây giữa hai lần
  kiểm tra lời nhắc (5–3600). Sửa tệp rồi chạy lại, không cần biên dịch.

### Dùng trên điện thoại

Điện thoại cùng Wi-Fi với máy tính: bấm đúp `ChayHabitFlowMobile.bat` rồi mở địa chỉ hiện trên màn hình. Nhắc giờ chỉ hiện khi trang còn mở.

Phím tắt: `Ctrl+1…6` chuyển trang, `Ctrl+N` thêm thói quen, `Esc` đóng hộp thoại.

### Bản WinForms

```powershell
dotnet run --project src/HabitFlow.GUI
```

Hoặc bấm đúp `ChayHabitFlow.bat`. Bản này có tệp CSDL riêng.

## Đóng gói

```powershell
dotnet publish src/HabitFlow.Web -c Release -r win-x64 --self-contained -o publish/HabitFlow-Web
Compress-Archive publish/HabitFlow-Web publish/HabitFlow-Web-win-x64.zip -Force
```

## Kiểm thử

```powershell
dotnet test
```

Kết quả hiện tại: 118 unit test + 16 integration test, tất cả đạt.

Unit test (Domain + Service với mock) và integration test (SQLite thật + dữ liệu mẫu, số liệu đối chiếu kết quả tính thủ công trong
`docs/DapAnDuLieuMau.md`). Ma trận truy vết quy tắc ↔ test: `docs/MaTranKiemThu.md`.

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `src/HabitFlow.Domain` | thực thể, quy tắc nghiệp vụ BR01–BR11, luật lặp (Strategy + Template Method), thống kê |
| `src/HabitFlow.BLL` | Service theo use case, phân quyền, giao diện repository / Unit of Work, `IReportExporter` |
| `src/HabitFlow.DAL` | SQLite + Dapper, repository, Unit of Work, nâng cấp lược đồ, dữ liệu mẫu |
| `src/HabitFlow.GUI` | WinForms: Design System (`Design/`), component tự vẽ (`Controls/`, `Views/`), trang (`Pages/`), hộp thoại (`Dialogs/`), adapter xuất Excel/PDF (`Export/`) |
| `src/HabitFlow.Web` | Blazor Server: trang (`Components/Pages/`), component (`Components/Shared/`), trạng thái phiên (`State/`), CSS responsive (`wwwroot/app.css`); dùng lại adapter xuất Excel/PDF của GUI |
| `Database/schema.sql` | lược đồ 9 bảng |
| `docs/` | phân tích (BFD, DFD, use case, sơ đồ tuần tự: `PhanTich.md`), biểu mẫu, Design System giao diện, ma trận kiểm thử, đáp án dữ liệu mẫu |
