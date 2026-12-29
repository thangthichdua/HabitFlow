# Ma trận truy vết kiểm thử (Rule ↔ TC ↔ Code)

Unit test chạy không cần CSDL: `dotnet test tests/HabitFlow.UnitTests`. Giá trị kỳ vọng được tính thủ công, không sao chép công thức của sản phẩm.
Kỹ thuật: EP = phân lớp tương đương, BVA = giá trị biên, ST = chuyển trạng thái, EX = ngoại lệ.

## Unit test – tầng Domain

| Quy tắc | TC | Kỹ thuật | Nhánh code được kiểm | Lớp test |
|---------|----|----------|----------------------|----------|
| BR01 Sinh lịch | TC01, TC02 | EP | `IntervalRecurrence.Generate`, bước phút | RecurrenceTests |
| BR01 | TC03, TC04, TC05 | BVA (31/01, 29/02, 1,5 năm) | `RecurrenceInterval.Step` – bước tháng tính từ mốc, không cộng dồn | RecurrenceTests |
| BR01 | TC06, TC07 | EP + EX | `RecurrenceInterval` – quy đổi phút/tháng, từ chối chu kỳ lẻ hoặc ≤ 0 | RecurrenceTests |
| BR01 | TC08 | BVA (qua nửa đêm) | bước giờ | RecurrenceTests |
| BR01 | TC09, TC10, TC12 | EP + EX | `WeekdayRecurrence` – bắt đầu giữa tuần, rỗng, khoảng cách vòng cuối tuần | RecurrenceTests |
| BR01 | TC11, TC11b | BVA | `MonthlyDayRecurrence` – ngày 31 ở tháng ngắn, bỏ ngày trước mốc | RecurrenceTests |
| BR01 / OCP | TC13, TC14 | EP | `Describe`, `ToSpec`, `RecurrenceRuleFactory.Register/Create` | RecurrenceTests |
| BR01 giới hạn | TC17 | BVA (3000 / 3024 lượt) | `PlanHabit.GenerateOccurrences` | PlanTests |
| BR02 Trùng lịch | TC36 | BVA (chồng 1 phút, chạm mép) | `ScheduleConflictDetector.FindFirst` | ScheduleConflictTests |
| BR02 | TC37, TC38, TC39, TC39b | EP + EX | trùng giữa hai khung mới, thông báo, quét qua nhiều khung | ScheduleConflictTests |
| BR02 | TC24 | EX | `Plan.AddHabit` – trùng thói quen trong kế hoạch | PlanTests |
| BR03 Hoàn thành | TC28 | BVA (20 / 19,99) | `HabitOccurrence.RecordResult` | OccurrenceTests |
| BR04 Thưởng, ghi bù | TC29 | BVA (20:59 / 21:00) | điều kiện `now < DueAt` cùng ngày | OccurrenceTests |
| BR04 | TC30, TC31, TC32 | BVA + EX | ghi trước ngày, ghi bù 2/3 ngày, số âm | OccurrenceTests |
| BR04 | TC33 | ST | sửa kết quả: Done → Pending, giữ thưởng ban đầu | OccurrenceTests |
| BR04 | TC34 | BVA + ST | `CloseIfOverdue` | OccurrenceTests |
| BR04 | TC50, TC50b | EX | `DailyJournal.Record` – chỉ nhật ký hôm nay, ghi bù vào hôm nay | EntityTests |
| BR05 Streak | TC40, TC41, TC42 | EP | `StreakCalculator` – ngày không lịch, lượt bỏ lỡ, lượt còn mở | StatisticsTests |
| BR06 Tỷ lệ | TC43, TC44, TC44b | EP + BVA | `CompletionStats.Of`, `Rate`, `RateText` | StatisticsTests |
| BR07 Lịch sử | TC18, TC19 | EP | `TargetSnapshot`, `onlyAfter` khi sinh lại | PlanTests |
| BR08 Trạng thái | TC20, TC21, TC22, TC25, TC26 | ST + EX | `Plan.MoveTo` (guard), `EnsureAcceptsResults`, `ChangePeriod` | PlanTests |
| BR09 Danh mục | TC48 | EX | `Habit.EnsureUsable` | EntityTests |
| BR10 Quyền / tài khoản | TC46, TC47 | ST + EX | `User.RegisterFailedLogin`, kiểm tên đăng nhập | EntityTests |
| BR11 Nhắc | TC16, TC35, TC35b | BVA | `PlanHabit.Reconfigure`, `HabitOccurrence.ShouldRemind` | PlanTests, OccurrenceTests |
| Bất biến khác | TC15, TC23, TC27, TC45, TC49 | EX + EP | thời lượng, thời hạn ≤ 5 năm, chuẩn hóa tên tiếng Việt, màu | PlanTests, EntityTests |
| Thói quen (giao diện mới) | TC51 | EP + EX | `Habit.Icon` mặc định, khóa biểu tượng hợp lệ, mô tả quá dài | UiSupportTests |
| BR08 ưu tiên | TC52 | ST + EX | `Plan.Priority` chỉ sửa khi Nháp / Đang chạy | UiSupportTests |
| Mô tả tần suất | TC53, TC53b | EP | câu mô tả chu kỳ; đủ 7 thứ = hằng ngày | UiSupportTests |
| Giới hạn số lượng | TC61 | BVA (1.000.000 / 1.000.001) | `Quantity.EnsureWithinMax` ở thói quen, lịch, kết quả | UiSupportTests |

## Unit test – tầng Service (Mock repository bằng NSubstitute + đồng hồ giả, không CSDL)

| Quy tắc | TC | Kiểm gì | Lớp test |
|---------|----|---------|----------|
| BR10 | SV01, SV02 | Khóa sau 5 lần sai và có lưu; không lộ tên đăng nhập tồn tại hay không | ServiceTests |
| BR02 | SV03, SV11 | Kích hoạt trùng lịch: không ghi gì, không Commit; xem trước chỉ cảnh báo | ServiceTests |
| BR10 | SV04, SV05, SV07 | Chặn tại Service: hủy kế hoạch người khác, ghi lượt người khác, Admin đọc dữ liệu cá nhân | ServiceTests |
| BR04 + UC05 | SV06 | Lưu nhật ký: thưởng sớm, cập nhật lượt + nhật ký + Commit đúng một lần | ServiceTests |
| BR04 | SV08 | Báo cáo chốt Bỏ lỡ lượt quá hạn ghi bù trước khi đếm | ServiceTests |
| BR09 | SV09, SV10 | Trùng tên danh mục có dấu không phân biệt hoa/thường; không xóa danh mục còn thói quen | ServiceTests |

## Integration test – SQLite thật + dữ liệu mẫu (`dotnet test tests/HabitFlow.IntegrationTests`)

| TC | Loại (checklist 5.2) | Kiểm gì |
|----|----------------------|---------|
| IT01 | Dữ liệu mẫu | Đủ 9 bảng, ≥ 150 bản ghi, 4 trạng thái kế hoạch, 3 trạng thái lượt, từ 09/2026, có lượt n–n |
| IT02 | **Đa bảng** | Kích hoạt kế hoạch: Plans + PlanHabitWeekdays + HabitOccurrences (14 lượt, tính thủ công) |
| IT03 | **Rollback tiêm lỗi** | Lỗi giả lập sau khi đã ghi 5 lượt → trạng thái vẫn Nháp, số lượt không đổi |
| IT04 | **Báo cáo khớp kết quả tính thủ công** | R1 tháng/tuần, R2, R3 khớp `docs/DapAnDuLieuMau.md` |
| IT05 | **RBAC tại Service** | Bình hủy kế hoạch / ghi lượt của An, Admin đọc danh mục → bị chặn; dữ liệu không đổi |
| IT06 | Cập nhật kế hoạch (UC04) | Lượt quá khứ giữ mục tiêu 20, lượt tương lai sinh lại với 25, số lượt tương lai không đổi |
| IT07 | Ghi bù + bảo mật | Ghi bù lượt 28/11 vào nhật ký 30/11, không thưởng; mật khẩu chỉ lưu dạng băm, salt khác nhau |
| IT08 | n–n nhật ký | Lượt ghi ở 2 nhật ký: kết quả hiệu lực là bản mới nhất, mỗi nhật ký giữ giá trị riêng |
| IT09 | Ghi một chạm (BR04) | Giữ ghi chú ngày; chỉ thưởng khi ghi trước giờ hẹn |
| IT10 | Tiến độ mục tiêu, tiến độ tuần | Đếm cả lượt tương lai; các ngày cộng lại khớp tháng; ngày có 2 lượt lịch, 1 đến hạn |
| IT11 | Dashboard | Lịch hôm nay và chuỗi theo từng thói quen |
| IT12 | Lên lịch vào mục tiêu đang chạy | Chỉ sinh lượt tương lai; không xóa được thói quen đã dùng |
| IT13 | Nâng cấp CSDL | Tệp CSDL phiên bản cũ được nâng cấp tại chỗ, giữ nguyên dữ liệu |
| IT14 | Mở rộng (OCP) | Kiểu lặp mới `LastWorkdayRecurrence` đăng ký từ ngoài: kích hoạt, lưu và đọc lại từ CSDL đúng; `src/` không đổi dòng nào |
| HabitStartDate | Ngày bắt đầu riêng (BR01) | Lưu/đọc lại đúng; là mốc cho xem trước, kích hoạt và sửa; ngoài thời hạn mục tiêu bị từ chối |
| RememberedLogin | Ghi nhớ đăng nhập | Dùng dữ liệu tài khoản mới nhất; token bị thu hồi khi đăng xuất, đổi mật khẩu, bị khóa |

## Kiểm tra đột biến (mutation) – Cổng K1, 30/11/2026, chạy lại 28/12/2026

Mỗi đột biến được tiêm riêng rồi chạy lại toàn bộ unit test; đột biến không bị phát hiện cho thấy bộ kiểm thử còn thiếu ca. Số trong bảng là của lần chạy lại (118 unit + 16 integration).

| Đột biến | Test FAIL | Kết quả |
|----------|----------:|---------|
| M1 BR03: `>=` thành `>` | 9 | Bị bắt |
| M2 BR02: chạm mép thành trùng | 2 | Bị bắt |
| M3 BR04: ghi bù 2 → 3 ngày | 3 | Bị bắt |
| M4 BR05: bỏ lỡ không cắt chuỗi | 3 | Bị bắt |
| M5 BR06: bỏ lượt hoàn thành sớm khỏi mẫu số | 1 | Bị bắt |
| M6 BR04: thưởng cả khi đúng giờ hẹn | 1 | Bị bắt |
| M7 BR08: cho Nháp → Hoàn tất | 1 | Bị bắt |
| M8 BR01: nới giới hạn 3000 lượt | 1 | Bị bắt |
| M9 BR09: cho gán danh mục của người khác | 1 | Bị bắt |

## Kiểm tra đột biến tầng Service/DAL – Cổng K2, 30/11/2026, chạy lại 28/12/2026

| Đột biến | Unit FAIL | Integration FAIL | Kết quả |
|----------|----------:|-----------------:|---------|
| B1 BR10: bỏ kiểm chủ sở hữu kế hoạch | 1 | 1 | Bị bắt |
| B2 ACID: Dispose Commit thay vì Rollback | 0 | 1 | Bị bắt |
| B3 BR10: bỏ kiểm lượt của người khác | 1 | 1 | Bị bắt |
| B4 SQL: lấy kết quả cũ nhất thay vì mới nhất | 0 | 1 | Bị bắt (lần đầu **không bị phát hiện** → bổ sung IT08) |
| B5 SQL: lọc "đến ngày" lệch 1 ngày | 0 | 6 | Bị bắt |
| B6 R3: bỏ lượt còn chờ | 0 | 1 | Bị bắt |
| B7 BR02: không kiểm trùng khi kích hoạt | 1 | 0 | Bị bắt |
