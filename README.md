# HabitFlow

Hệ thống quản lý mục tiêu và thói quen cá nhân (Habit Tracker): tạo thói quen, gom thành mục tiêu có hạn chót với lịch lặp tùy chỉnh,
đánh dấu hoàn thành một chạm, xem lịch ngày/tuần/tháng, nhắc trước giờ thực hiện, thống kê và xuất báo cáo Excel/PDF.

Bài tập lớn học phần Lập trình hướng đối tượng (MI4090), đề tài Xây dựng Hệ thống Thông tin Quản lý.

## Chạy ứng dụng

Yêu cầu: Windows 10/11, .NET SDK 10.

```powershell
dotnet run --project src/HabitFlow.GUI
```

Hoặc bấm đúp `ChayHabitFlow.bat` ở thư mục gốc: tự build rồi mở ứng dụng (cùng CSDL với lệnh trên).

Lần chạy đầu, ứng dụng tự tạo CSDL SQLite (`bin/.../Data/habitflow.db`, cấu hình trong `appsettings.json`) và nạp dữ liệu mẫu
lấy **hôm nay** làm mốc. Tệp CSDL tạo từ phiên bản cũ được nâng cấp tại chỗ. Muốn nạp lại dữ liệu mẫu từ đầu: đóng ứng dụng,
xóa tệp `habitflow.db` rồi chạy lại.

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `anna` | `Anna@123` | Thành viên – dữ liệu demo chính |
| `binh` | `Binh@123` | Thành viên – chứng minh dữ liệu tách theo người dùng |
| `admin` | `Admin@123` | Quản trị viên – chỉ quản lý tài khoản |

Phím tắt: `Ctrl+1…6` chuyển trang, `Ctrl+N` thêm thói quen, `Esc` đóng hộp thoại.

## Kiểm thử

```powershell
dotnet test
```

Kết quả hiện tại: 118 unit test + 15 integration test, tất cả đạt.

Unit test (Domain + Service với mock) và integration test (SQLite thật + dữ liệu mẫu, số liệu đối chiếu đáp án tính tay trong
`docs/DapAnDuLieuMau.md`). Ma trận truy vết quy tắc ↔ test: `docs/MaTranKiemThu.md`.

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `src/HabitFlow.Domain` | thực thể, quy tắc nghiệp vụ BR01–BR11, luật lặp (Strategy + Template Method), thống kê |
| `src/HabitFlow.BLL` | Service theo use case, phân quyền, giao diện repository / Unit of Work, `IReportExporter` |
| `src/HabitFlow.DAL` | SQLite + Dapper, repository, Unit of Work, nâng cấp lược đồ, dữ liệu mẫu |
| `src/HabitFlow.GUI` | WinForms: Design System (`Design/`), component tự vẽ (`Controls/`, `Views/`), trang (`Pages/`), hộp thoại (`Dialogs/`), adapter xuất Excel/PDF (`Export/`) |
| `Database/schema.sql` | lược đồ 9 bảng |
| `docs/` | phân tích, Design System giao diện, ma trận kiểm thử, đáp án dữ liệu mẫu |
