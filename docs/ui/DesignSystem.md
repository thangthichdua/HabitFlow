# HabitFlow – Design System (giao diện mới, 30/11/2026)

Phong cách: tối giản hiện đại, lấy cảm hứng từ Notion (bố cục, khoảng trắng), Habitify (thẻ thói quen, chuỗi ngày),
Sunsama (danh sách việc trong ngày) và TickTick (lịch). Dựng bằng WinForms nhưng toàn bộ thành phần được tự vẽ (GDI+)
để có bo góc, bóng nhẹ, trạng thái rê chuột và chuyển động.

## Màu (`Design/Theme.cs`)

| Vai trò | Mã | Dùng cho |
|---|---|---|
| Nền ứng dụng | `#F5F6FA` | vùng nội dung |
| Thanh bên | `#FAFAFC` | sidebar, thanh tiêu đề cửa sổ |
| Bề mặt | `#FFFFFF` | thẻ, hộp thoại |
| Viền / đường chia | `#E6E8EF` / `#EFF1F5` | khung thẻ, bảng |
| Chữ chính / phụ / mờ | `#1B1F2E` / `#565E72` / `#8D93A6` | phân cấp thông tin |
| Màu nhấn (mặc định Chàm) | `#5B5BEB` | nút chính, trạng thái đang chọn, biểu đồ |
| Thành công / Cảnh báo / Lỗi | `#1F9D63` / `#D48806` / `#E5484D` | hoàn thành / ghi bù, nháp / bỏ lỡ, xóa |
| Chuỗi ngày / Điểm thưởng | `#F97316` / `#F5A524` | 🔥, ★ |

Người dùng chọn được 4 màu nhấn (Chàm, Xanh dương, Tím, Xanh ngọc) ở **Cài đặt → Giao diện**; các sắc độ hover / nền nhạt
được suy ra tự động (`Accent`). Danh mục dùng bảng 10 màu dịu (`Theme.CategoryColors`).

## Chữ

Segoe UI Variable (Text cho nội dung, Display Semibold cho tiêu đề), dự phòng Segoe UI trên Windows 10.
Cỡ: H1 17,25pt (tiêu đề trang) · H2 13,5pt · Title 11,25pt (tiêu đề thẻ) · Body 9,75pt · Small 9pt · Caption 8,25pt · KPI 20,25pt.

## Khoảng cách, bo góc, bóng

Lưới 4px: 4 / 8 / 12 / 16 / 24 / 32. Bo góc: thẻ 14px, nút & ô nhập 9px, nhãn 999px (viên thuốc).
Bóng đổ 2 mức (nghỉ / rê chuột) vẽ bằng nhiều lớp mờ. Mọi kích thước nhân hệ số DPI (`Theme.S`).

## Icon

- Điều hướng và nút: font **Segoe Fluent Icons** (dự phòng Segoe MDL2 Assets) – `Design/Icons.cs`.
- Thói quen: 30 emoji đơn sắc tô theo màu danh mục; CSDL chỉ lưu khóa (`Habits.Icon`, ví dụ `run`, `book`).

## Thành phần (`Controls/`, `Views/`)

| Thành phần | Ghi chú |
|---|---|
| `AppButton` (Primary, Secondary, Ghost, Soft, Danger), `IconButton` | kế thừa `Button` nên giữ phím Enter/Space, AcceptButton, trình đọc màn hình; có trạng thái *Busy* (vòng xoay) |
| `TextField`, `NumberField`, `TimeField`, `SelectField`, `DateField` | nhãn trên, viền màu nhấn khi nhập, lỗi đỏ ngay dưới ô (gắn bởi `Guard` theo `ValidationException.Field`) |
| `Segmented`, `ChipBar`, `Switch`, `WeekdayPicker`, `SwatchPicker`, `IconPicker` | có chuyển động trượt / bật tắt |
| `Card`, `SectionCard`, `PageHeader`, `EmptyState`, `Banner` | khung trang thống nhất |
| `Stack`, `Columns`, `HRow`, `CardGrid`, `ScrollHost` | bố cục co giãn theo bề ngang cửa sổ |
| `ProgressRing`, `ProgressLine`, `WeekBars`, `TrendChart`, `RankList`, `Heatmap` | biểu đồ có ý nghĩa, chạy mượt khi nạp |
| `Toast`, `ModalForm`, `ConfirmDialog`, `PromptDialog`, `Popover` | phản hồi thao tác, xác nhận trước khi xóa/hủy |
| `KpiTile`, `TodayRow`, `HabitCard`, `GoalCard`, `GoalRow`, `StreakList`, `CalendarView`, `ScheduleEditor` | thành phần nghiệp vụ |

## Màn hình

| Màn hình | Lớp | Nội dung chính |
|---|---|---|
| Đăng nhập / Đăng ký | `frm000_dang_nhap` | khối giới thiệu + form, chuyển qua lại trong cùng cửa sổ |
| Tổng quan | `frm001_tong_quan` | lời chào theo giờ, 4 chỉ số, việc hôm nay (một chạm), ghi bù, ghi chú ngày, tiến độ tuần, mục tiêu, chuỗi ngày |
| Thói quen | `frm002_thoi_quen` | chip danh mục, tìm kiếm, thẻ thói quen, menu thẻ, chi tiết + heatmap |
| Mục tiêu | `frm003_muc_tieu` | thẻ tiến độ theo trạng thái, soạn mục tiêu, xem trước lịch, cảnh báo trùng giờ |
| Lịch | `frm004_lich` | Ngày / Tuần / Tháng, hạn chót mục tiêu, chi tiết ngày, đánh dấu ngay trên lịch |
| Thống kê | `frm005_thong_ke` | chỉ số, xu hướng, duy trì tốt nhất / hay bỏ lỡ, R1–R3, lịch sử, xuất Excel/PDF |
| Cài đặt | `frm006_cai_dat` | hồ sơ, mật khẩu, màu nhấn, trang mở đầu, nhắc nhở, dữ liệu |
| Tài khoản (Admin) | `frm007_tai_khoan` | danh sách, khóa/mở, đặt lại mật khẩu, thêm tài khoản |

Phím tắt: `Ctrl+1…6` chuyển trang, `Ctrl+N` thêm thói quen, `Esc` đóng hộp thoại.
