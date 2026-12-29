# Biểu mẫu nghiệp vụ ↔ form trên web

Bốn biểu mẫu dưới đây do tác giả xây dựng, mô phỏng cách theo dõi thói quen bằng sổ tay; đây không phải biểu mẫu thu thập từ thực tế.
Mỗi trường trên biểu mẫu tương ứng với một ô nhập hoặc một cột trên web và một cột trong CSDL.

| Biểu mẫu | Chức năng | Form trên web |
|---|---|---|
| BM01 Phiếu thói quen | F2.3 Soạn thói quen | hộp Thói quen |
| BM02 Phiếu mục tiêu và lịch thực hiện | F3.2 Soạn mục tiêu, F3.3 Đặt lịch thói quen | hộp Mục tiêu, hộp Lịch thói quen |
| BM03 Nhật ký thực hiện hằng ngày | F4.1 Ghi nhật ký ngày, F4.2 Xem lịch | trang Tổng quan, trang Lịch |
| BM04 Báo cáo tổng kết kỳ | F5.1 Lập báo cáo | trang Thống kê |

## BM01 – Phiếu thói quen

| Ô trên giấy | Ô trên web | Cột CSDL |
|---|---|---|
| Tên thói quen | Tên thói quen | `Habits.Name` |
| Lĩnh vực | Danh mục | `Habits.CategoryId` → `HabitCategories.Name` |
| Đơn vị đo (phút, trang, ly) | Đơn vị | `Habits.Unit` |
| Mỗi lần cần làm bao nhiêu | Mục tiêu mặc định | `Habits.DefaultTarget` |
| Ghi thêm | Mô tả | `Habits.Description` |

## BM02 – Phiếu mục tiêu và lịch thực hiện (Master–Detail)

| Phần | Ô trên giấy | Ô trên web | Cột CSDL |
|---|---|---|---|
| Đầu phiếu | Tên mục tiêu | Tên mục tiêu | `Plans.Name` |
| Đầu phiếu | Từ ngày – đến ngày | Bắt đầu – Hạn chót | `Plans.StartDate`, `EndDate` |
| Đầu phiếu | Mức quan trọng | Mức ưu tiên | `Plans.Priority` |
| Dòng chi tiết | Thói quen | Thói quen | `PlanHabits.HabitId` |
| Dòng chi tiết | Làm vào ngày nào | Tần suất (hằng ngày, theo thứ, tùy chỉnh) | `PlanHabits.RecurrenceKind`, `IntervalValue`, `IntervalUnit`, `MonthDay`; `PlanHabitWeekdays` |
| Dòng chi tiết | Mấy giờ, trong bao lâu | Giờ, Thời lượng | `PlanHabits.StartTime`, `DurationMinutes` |
| Dòng chi tiết | Mục tiêu mỗi lần | Mục tiêu mỗi lượt | `PlanHabits.TargetValue` |

Với biểu mẫu giấy, người dùng phải tự kiểm tra trùng giờ. Trên web, hệ thống tự động kiểm tra khi xem trước và khi kích hoạt (BR02).

## BM03 – Nhật ký thực hiện hằng ngày (Master–Detail)

| Phần | Ô trên giấy | Trên web | Cột CSDL |
|---|---|---|---|
| Đầu trang | Ngày | ngày hôm nay | `DailyJournals.JournalDate` |
| Đầu trang | Cảm nhận trong ngày | Ghi chú hôm nay | `DailyJournals.Note` |
| Dòng chi tiết | Giờ, việc cần làm | dòng trong "Việc hôm nay" | `HabitOccurrences.DueAt`, `Habits.Name` |
| Dòng chi tiết | Mục tiêu | số bên phải dấu "/" | `HabitOccurrences.TargetSnapshot` |
| Dòng chi tiết | Đã làm được | số bên trái dấu "/" (Ghi tiến độ) | `JournalEntries.ActualValue` |
| Dòng chi tiết | Dấu ✔ | vòng tròn đánh dấu | `HabitOccurrences.Status` (tính từ thực tế ≥ mục tiêu, BR03) |

## BM04 – Báo cáo tổng kết kỳ

| Cột trên giấy | Cột trên web (bảng R1) | Cách tính |
|---|---|---|
| Tuần / tháng | Kỳ | nhóm `HabitOccurrences.DueAt` theo tuần hoặc tháng |
| Số lần phải làm | Đến hạn | số lượt đã đến hạn (BR06) |
| Số lần làm đủ | Hoàn thành | số lượt trạng thái Hoàn thành |
| Tỷ lệ | Tỷ lệ | Hoàn thành ÷ Đến hạn, làm tròn 1 chữ số |
| Tổng cuối bảng | dòng Tổng | cộng các kỳ |
