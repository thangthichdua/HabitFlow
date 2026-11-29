# Ma trận truy vết kiểm thử (Rule ↔ TC ↔ Code)

Unit test chạy không cần CSDL: `dotnet test tests/HabitFlow.UnitTests`. Giá trị kỳ vọng tính tay, không chép công thức của sản phẩm.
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

Integration test (CSDL thật, đa bảng, rollback, báo cáo, phân quyền tại Service) bổ sung ở Khối 3.

## Kiểm tra đột biến (mutation) – Cổng K1, 30/11/2026

Mỗi đột biến được tiêm riêng rồi chạy lại toàn bộ unit test; đột biến "sống sót" nghĩa là bộ test có lỗ hổng.

| Đột biến | Test FAIL | Kết quả |
|----------|----------:|---------|
| M1 BR03: `>=` thành `>` | 8 | Bị bắt |
| M2 BR02: chạm mép thành trùng | 2 | Bị bắt |
| M3 BR04: ghi bù 2 → 3 ngày | 3 | Bị bắt |
| M4 BR05: bỏ lỡ không cắt chuỗi | 3 | Bị bắt |
| M5 BR06: bỏ lượt hoàn thành sớm khỏi mẫu số | 1 | Bị bắt |
| M6 BR04: thưởng cả khi đúng giờ hẹn | 1 | Bị bắt |
| M7 BR08: cho Nháp → Hoàn tất | 1 | Bị bắt |
| M8 BR01: nới giới hạn 3000 lượt | 1 | Bị bắt |
| M9 BR09: cho gán danh mục của người khác | 1 | Bị bắt |
