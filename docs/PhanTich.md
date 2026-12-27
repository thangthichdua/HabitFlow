# HabitFlow – Phân tích (Khối 1)

Tài liệu nền cho code và cho báo cáo. Sản phẩm chính là **bản web** (`src/HabitFlow.Web`); "form" trong tài liệu này là một trang hoặc một hộp thoại trên web. Lược đồ CSDL đầy đủ: [`Database/schema.sql`](../Database/schema.sql).

## 1. Sơ đồ phân cấp chức năng (BFD)

Theo khung của thầy: 3 nhánh chung (F1, F2, F5) + 2 nhánh riêng (F3, F4). Mỗi nút lá là một động từ và ứng với đúng một form (checklist 3.1): 14 chức năng ↔ 14 form.

```
Quản lý mục tiêu và thói quen cá nhân
├── F1 Quản trị hệ thống
│   ├── F1.1 Đăng nhập ................. trang Đăng nhập
│   ├── F1.2 Quản lý tài khoản ......... trang Tài khoản (Admin)
│   ├── F1.3 Tạo tài khoản ............. hộp Thêm tài khoản (Admin)
│   └── F1.4 Thiết lập cá nhân ......... trang Cài đặt
├── F2 Quản lý thói quen
│   ├── F2.1 Quản lý danh mục .......... hộp Danh mục
│   ├── F2.2 Tra cứu thói quen ......... trang Thói quen
│   └── F2.3 Soạn thói quen ............ hộp Thói quen
├── F3 Quản lý mục tiêu
│   ├── F3.1 Tra cứu mục tiêu .......... trang Mục tiêu
│   ├── F3.2 Soạn mục tiêu ............. hộp Mục tiêu
│   └── F3.3 Đặt lịch thói quen ........ hộp Lịch thói quen
├── F4 Theo dõi thực hiện
│   ├── F4.1 Ghi nhật ký ngày .......... trang Tổng quan
│   └── F4.2 Xem lịch .................. trang Lịch
└── F5 Lập báo cáo thống kê
    ├── F5.1 Lập báo cáo ............... trang Thống kê
    └── F5.2 Xem chi tiết thói quen .... hộp Chi tiết thói quen
```

Hủy, Kích hoạt, Hoàn tất, Xuất tệp chỉ là **nút** trên form nên không phải chức năng. Nhắc trước giờ do hệ thống tự chạy, không có form riêng.

### Form ↔ tệp ↔ Service

| Chức năng | Tệp trong `src/HabitFlow.Web/Components` | Service (BLL) |
|---|---|---|
| F1.1 | `Layout/Frm000_dang_nhap.razor` | `AuthService.Login`, `Register` |
| F1.2, F1.3 | `Pages/Frm007_ht_tai_khoan.razor` | `AccountService` |
| F1.4 | `Pages/Frm006_ht_cai_dat.razor` | `AuthService.UpdateProfile`, `ChangePassword` |
| F2.1 | `Shared/Frm008_dm_danh_muc.razor` | `CategoryService` |
| F2.2 | `Pages/Frm002_dm_thoi_quen.razor` | `ReportService.Board`, `HabitService` |
| F2.3 | `Shared/Frm009_dm_soan_thoi_quen.razor` | `HabitService`, `PlanService.ScheduleHabit` |
| F3.1 | `Pages/Frm003_nv_muc_tieu.razor` | `ReportService.Goals` |
| F3.2 | `Shared/Frm010_nv_soan_muc_tieu.razor` | `PlanService.SaveDraft`, `Preview`, `Activate`, `UpdateActive`, `Complete`, `Cancel` |
| F3.3 | hộp lịch trong `Shared/Frm010_nv_soan_muc_tieu.razor` + `Shared/Frm011_nv_dat_lich.razor` | `RecurrenceRuleFactory.Create` (qua `PlanService`) |
| F4.1 | `Pages/Frm001_nv_tong_quan.razor`, `Shared/ProgressDialog.razor` | `JournalService.GetToday`, `Record`, `SaveNote` |
| F4.2 | `Pages/Frm004_nv_lich.razor` | `ReportService.Search` |
| F5.1 | `Pages/Frm005_bc_thong_ke.razor` | `ReportService.PlanVsActual`, `Retention`, `Incomplete`, `Search`; `IReportExporter` |
| F5.2 | `Shared/Frm012_bc_chi_tiet_thoi_quen.razor` | `ReportService.Search` |
| (tự động) | `Layout/MainLayout.razor` | `ReminderService.CollectDue` |

Mẫu giấy tương ứng với từng form: [`BieuMau.md`](BieuMau.md).

## 2. Use case

| UC | Tên | Tác nhân | Form | Service | Giao dịch phức hợp |
|----|-----|----------|------|---------|--------------------|
| UC01 | Đăng nhập, tự đăng ký | Khách | F1.1 | `AuthService` | – |
| UC02 | Quản lý danh mục và thói quen | Member | F2.1, F2.2, F2.3 | `CategoryService`, `HabitService` | – |
| UC03 | Lập và kích hoạt mục tiêu | Member | F3.2, F3.3 | `PlanService.Activate` | **Có**: Plans, PlanHabits, PlanHabitWeekdays, HabitOccurrences |
| UC04 | Cập nhật mục tiêu đang chạy | Member | F3.2, F3.3 | `PlanService.UpdateActive` | **Có**: sửa PlanHabits, xóa lượt tương lai chưa ghi nhận, sinh lại |
| UC05 | Ghi nhật ký ngày | Member | F4.1, F4.2 | `JournalService.Record` | **Có**: DailyJournals, JournalEntries, trạng thái + thưởng của HabitOccurrences |
| UC06 | Xem lịch, tra cứu lịch sử | Member | F4.2, F5.1, F5.2 | `ReportService.Search` | – |
| UC07 | Lập và xuất báo cáo | Member | F5.1 | `ReportService`, `IReportExporter` | – |
| UC08 | Quản trị tài khoản | Admin | F1.2, F1.3 | `AccountService` | – |

## 3. Quy tắc nghiệp vụ (tiền / hậu điều kiện)

| Mã | Tiền điều kiện | Hậu điều kiện / kết quả | Lớp chịu trách nhiệm |
|----|----------------|--------------------------|----------------------|
| BR01 Sinh lịch | Kế hoạch có ≥1 thói quen; chu kỳ > 0 và quy được về phút (giờ) hoặc tháng (tháng/năm) nguyên | Các lượt nằm trong [ngày bắt đầu, EndDate]; ngày bắt đầu là `PlanHabits.ScheduleStartDate` nếu thói quen có ngày riêng (phải nằm trong thời hạn mục tiêu), không thì là ngày bắt đầu mục tiêu; mốc tính từ ngày bắt đầu, không cộng dồn (31/01 + 1 tháng → 28/29/02, +2 tháng → 31/03) | `RecurrenceRule` + lớp con |
| BR02 Chống trùng lịch | Khung giờ `[DueAt, DueAt + Duration)` mới | Chồng ≥1 phút với lượt khác của cùng người dùng → `ScheduleConflictException`; chạm mép (08:00 kết thúc, 08:00 bắt đầu) hợp lệ | `ScheduleConflictDetector` |
| BR03 Hoàn thành | Mục tiêu > 0, kết quả ≥ 0 | Đạt khi kết quả ≥ mục tiêu | `HabitOccurrence.RecordResult` |
| BR04 Thưởng sớm | Thời điểm ghi ≤ hết ngày của lượt; không ghi lượt của ngày mai trở đi | +1 điểm nếu đạt trước giờ hẹn trong cùng ngày; ghi bù ≤ 2 ngày, không thưởng; quá 2 ngày → Bỏ lỡ | `HabitOccurrence`, `IClock` |
| BR05 Streak | Danh sách lượt đã đến hạn của thói quen | Ngày không có lịch không làm đứt chuỗi; lượt đến hạn bị bỏ lỡ mới làm đứt | `StreakCalculator` |
| BR06 Tỷ lệ | Kỳ báo cáo | Mẫu số = lượt đã đến hạn; 0 lượt → "Chưa có dữ liệu" | `ReportService` |
| BR07 Lịch sử | Kế hoạch Đang chạy được sửa | Lượt đã ghi nhận và lượt quá khứ giữ nguyên (TargetSnapshot); chỉ lượt tương lai chưa ghi nhận được sinh lại | `Plan.UpdateHabit`, `PlanService` |
| BR08 Trạng thái | Nháp → Đang chạy → Hoàn tất / Hủy | Chuyển trạng thái khác bị guard chặn (`InvalidStateTransitionException`); hủy kế hoạch xóa lượt tương lai chưa ghi nhận, giữ lịch sử | `Plan` |
| BR09 Danh mục trước | Người dùng đã có ≥1 danh mục | Thói quen gắn đúng danh mục của mình; không xóa danh mục còn thói quen (CSDL cũng chặn bằng khóa ngoại kép) | `Habit`, `CategoryService` |
| BR10 Phân quyền | Mọi lời gọi Service mang `UserSession` | Đọc/sửa dữ liệu của người khác → `AuthorizationException`; Admin không đọc nhật ký cá nhân | Guard trong mọi Service |
| BR11 Nhắc | 0 ≤ độ sớm < chu kỳ | Mỗi lượt nhắc tối đa 1 lần (`ReminderSentAt`) | `ReminderService` |

Giới hạn chống treo UI: kế hoạch ≤ 5 năm; mỗi thói quen ≤ 3.000 lượt/kế hoạch.

Giới hạn số lượng (`Quantity`): mục tiêu mặc định, mục tiêu mỗi lượt và kết quả thực tế nằm trong [0; 1.000.000] – giá trị lớn hơn bị từ chối ngay ở ô nhập, để cột REAL của SQLite luôn đọc lại đúng giá trị đã ghi.

Ghi nhớ đăng nhập: CSDL chỉ lưu bản băm SHA-256 của token (`Users.RememberTokenHash`); token gốc do trình duyệt giữ ở dạng đã mã hóa (`ProtectedLocalStorage`, hoặc `ProtectedSessionStorage` khi không chọn ghi nhớ). Đăng xuất, đổi/đặt lại mật khẩu hoặc bị khóa đều thu hồi token.

## 4. Ma trận phân quyền

| Chức năng | Khách | Member | Admin |
|-----------|:-----:|:------:|:-----:|
| Đăng nhập, tạo tài khoản Member | ✔ | – | – |
| Hồ sơ, đổi mật khẩu của mình | – | ✔ | ✔ |
| Danh mục, thói quen, kế hoạch, nhật ký, báo cáo | – | ✔ (chỉ dữ liệu của mình) | ✘ |
| Khóa / mở khóa, đặt lại mật khẩu tài khoản khác | – | ✘ | ✔ |

Quyền được kiểm ở Service (BR10); menu ẩn/hiện chỉ là lớp phụ trên giao diện.

## 5. Mô hình dữ liệu (tóm tắt ERD)

- Phiên bản schema 4 (`PRAGMA user_version`); CSDL tạo từ phiên bản cũ được nâng cấp tại chỗ, giữ nguyên dữ liệu.
- `Users` 1–n `HabitCategories` 1–n `Habits`; `Users` 1–n `Plans`; `Users` 1–n `DailyJournals`.
- **n–n có thuộc tính 1:** `Plans` ↔ `Habits` qua `PlanHabits` (mục tiêu, kiểu lặp, giờ bắt đầu, thời lượng, nhắc trước).
- `PlanHabits` 1–n `PlanHabitWeekdays` (chỉ dùng cho kiểu lặp theo thứ); `PlanHabits` 1–n `HabitOccurrences`.
- **n–n có thuộc tính 2:** `DailyJournals` ↔ `HabitOccurrences` qua `JournalEntries` (kết quả thực tế, thời điểm ghi). Một lượt có thể được ghi ở nhật ký ngày của nó rồi ghi bù/sửa ở nhật ký ngày sau; bản ghi mới nhất là kết quả hiệu lực, các bản cũ là vết lịch sử.
- Thuộc tính lịch sử: `HabitOccurrences.TargetSnapshot` (giống `DonGiaBan` trong `ChiTietHoaDon`).
- Cột thêm cho giao diện mới: `Habits.Icon`, `Habits.Description` (biểu tượng, mô tả thói quen); `Plans.Priority` (mức ưu tiên); `PlanHabits.ScheduleStartDate` (ngày bắt đầu riêng của thói quen trong mục tiêu, NULL = theo mục tiêu); `Users.RememberTokenHash` (băm token ghi nhớ đăng nhập).

## 6. Wireframe ban đầu (duyệt D1 ngày 30/11/2026)

> Đây là bản phác trước khi viết code, giữ lại để đối chiếu quá trình thiết kế. Tên `frm...` là mã form lúc phác thảo.
> Giao diện hiện tại đã gộp và đổi tên theo bảng ở mục 1; phong cách xem `docs/ui/DesignSystem.md`.

| Form lúc phác thảo | Form hiện tại |
|---|---|
| frm000_dang_nhap | F1.1 trang Đăng nhập |
| frm001_dm_danh_muc_thoi_quen | F2.1 hộp Danh mục, F2.2 trang Thói quen, F2.3 hộp Thói quen |
| frm002_nv_lap_ke_hoach | F3.1 trang Mục tiêu, F3.2 hộp Mục tiêu, F3.3 hộp Lịch thói quen |
| frm003_nv_nhat_ky_ngay | F4.1 trang Tổng quan |
| frm004_nv_tra_cuu_lich | F5.1 trang Thống kê – bảng Lịch sử |
| frm005_bc_dashboard | F4.1 trang Tổng quan (số liệu hôm nay), F5.1 trang Thống kê (R1–R3) |
| frm006_ht_tai_khoan | F1.2 trang Tài khoản, F1.3 hộp Thêm tài khoản |
| frm007_ht_ho_so | F1.4 trang Cài đặt |
| frm008_nv_lich_bieu | F4.2 trang Lịch |

Luồng người dùng mới: **Tạo tài khoản → Danh mục → Thói quen → Kế hoạch → Kích hoạt → Nhật ký hằng ngày → Dashboard.**

### Shell chính (không tính vào định mức)

```
┌ HabitFlow ─────────────────────────────────────────────────────────────┐
│ Hệ thống  Danh mục  Kế hoạch  Thực hiện  Báo cáo                       │
├────────────────────────────────────────────────────────────────────────┤
│                                                                        │
│   [ form con mở ở vùng này, mỗi lần một form ]                         │
│                                                                        │
├────────────────────────────────────────────────────────────────────────┤
│ Anna (Member) │ Thứ Hai 30/11/2026 │ Sắp đến hạn: Đọc sách 21:00       │
└────────────────────────────────────────────────────────────────────────┘
```

### frm000_dang_nhap (không tính vào định mức)

```
┌ Đăng nhập ───────────────────────┐
│ Tên đăng nhập [______________]   │
│ Mật khẩu      [______________]   │
│        [ Đăng nhập ]             │
│  Chưa có tài khoản? Tạo mới      │
└──────────────────────────────────┘
```
Sai mật khẩu 5 lần liên tiếp → khóa tài khoản, cần Admin mở.

### frm001_dm_danh_muc_thoi_quen – Master-Detail (F2)

```
┌ Danh mục & thói quen ────────────────────────────────────────────────────┐
│ DANH MỤC                      │ THÓI QUEN TRONG "Sức khỏe"               │
│ ┌──┬──────────────┬─────┐     │ ┌──────────────┬───────┬────────┬──────┐ │
│ │# │ Tên          │ Số TQ│    │ │ Tên          │ Đơn vị│ MT m.định│ T.thái│ │
│ │1 │ Sức khỏe     │  3  │◄    │ │ Chạy bộ      │ phút  │     30 │ Đang │ │
│ │2 │ Học tập      │  2  │     │ │ Uống nước    │ ly    │      8 │ Đang │ │
│ └──┴──────────────┴─────┘     │ └──────────────┴───────┴────────┴──────┘ │
│ [Thêm][Sửa][Xóa][▲][▼]        │ Tên [__________]  Danh mục [Sức khỏe ▼][+]│
│                               │ Đơn vị [____]  Mục tiêu m.định [____]    │
│                               │ [Thêm] [Lưu] [Lưu trữ]                   │
└──────────────────────────────────────────────────────────────────────────┘
```
Chưa có danh mục nào → khung thói quen bị khóa, hiện gợi ý "Hãy tạo danh mục trước". Nút **[+]** tạo nhanh danh mục mới ngay khi đang nhập thói quen.

### frm002_nv_lap_ke_hoach – Master-Detail (F3)

```
┌ Lập kế hoạch ──────────────────────────────────────────────────────────────┐
│ Kế hoạch: [Tháng 12 ▼] [Mới]     Lọc trạng thái [Tất cả ▼]                 │
│ Tên [Tháng 12 - rèn luyện ]  Từ [01/12/2026] Đến [31/12/2026]  Trạng thái: Nháp│
│ Ghi chú [______________________________________]                          │
│ ┌──────────────┬────────┬──────┬───────────────────────┬──────┬─────┬──────┐ │
│ │ Thói quen    │Mục tiêu│Đơn vị│ Lịch lặp              │ Giờ  │ Phút│ Nhắc │ │
│ │ Chạy bộ      │     30 │ phút │ Mỗi 1,5 ngày          │ 06:00│  30 │ 15'  │ │
│ │ Đọc sách     │     20 │ trang│ T2, T4, T6            │ 21:00│  45 │ 10'  │ │
│ └──────────────┴────────┴──────┴───────────────────────┴──────┴─────┴──────┘ │
│ Thói quen [Đọc sách ▼]  Mục tiêu [20]                                     │
│ Lặp: (•) Mỗi [1,5] [Ngày ▼]  ( ) Theo thứ [T2☑ T3☐ T4☑ T5☐ T6☑ T7☐ CN☐]   │
│      ( ) Ngày [15] hằng tháng                                            │
│ Giờ bắt đầu [21:00]  Thời lượng [45] phút  Nhắc trước [10] phút          │
│ ⚠ Trùng khung giờ với "Học tiếng Anh" 21:00–21:30 Thứ Hai 07/12/2026      │
│ [Thêm vào KH] [Bỏ khỏi KH]          Xem trước: 47 lượt (01/12 21:00, …)    │
│ [Lưu nháp] [Kích hoạt] [Cập nhật] [Hoàn tất] [Hủy KH]                       │
└────────────────────────────────────────────────────────────────────────────┘
```
Nút bật/tắt theo trạng thái (Nháp: Lưu nháp, Kích hoạt; Đang chạy: Cập nhật, Hoàn tất, Hủy). Cảnh báo trùng lịch hiện ngay khi đổi giờ/lịch, ô lỗi có dấu đỏ (ErrorProvider); Service vẫn chặn lần nữa khi lưu.

### frm003_nv_nhat_ky_ngay – Master-Detail (F4)

```
┌ Nhật ký ngày ──────────────────────────────────────────────────────────────────┐
│ NHẬT KÝ           │ Nhật ký 30/11/2026 (hôm nay – được ghi)                    │
│ ┌──────────┬────┐ │ Ghi chú [Hôm nay hơi mệt__________________]                 │
│ │ Ngày     │ %  │ │ ┌──────────┬──────┬───────────┬────────┬────────┬──────────┬─────┐ │
│ │30/11/2026│ 50 │◄│ │ Ngày lượt│ Giờ  │ Thói quen │Mục tiêu│Thực tế │Trạng thái│Thưởng│ │
│ │29/11/2026│100 │ │ │30/11/2026│ 06:00│ Chạy bộ   │  30 phút│ [ 35 ]│Hoàn thành│  +1 │ │
│ │28/11/2026│ 67 │ │ │30/11/2026│ 21:00│ Đọc sách  │20 trang│ [ 12 ] │ Chưa đạt │     │ │
│ └──────────┴────┘ │ │29/11 ghi bù│21:00│ Đọc sách │20 trang│ [ 20 ] │Hoàn thành│     │ │
│                   │ └──────────┴──────┴───────────┴────────┴────────┴──────────┴─────┘ │
│                   │ Hoàn thành 2/3 (66,7%)  Thưởng: 1          [ Lưu nhật ký ]   │
└────────────────────────────────────────────────────────────────────────────────┘
```
Bên trái là danh sách nhật ký (Master); chọn một ngày thì bên phải tự nạp các dòng (Detail). Chỉ **nhật ký hôm nay** được ghi; nó gồm các lượt của hôm nay và các lượt **chưa đạt của 2 ngày trước** (dòng "ghi bù", không có thưởng). Nhật ký các ngày trước chỉ để xem lại. Vì một lượt có thể được ghi ở nhật ký ngày của nó rồi ghi bù ở nhật ký hôm sau, `JournalEntries` là liên kết n–n thật. Tổng % và trạng thái cập nhật ngay khi gõ "Thực tế".

### frm004_nv_tra_cuu_lich (F4)

```
┌ Tra cứu lịch & lịch sử ────────────────────────────────────────────────────┐
│ Từ [01/11/2026] Đến [30/11/2026] Danh mục [Tất cả ▼] Thói quen [Tất cả ▼] │
│ Kế hoạch [Tất cả ▼] Trạng thái [Tất cả ▼]          [ Lọc ] [ Xóa lọc ]     │
│ ┌──────────┬──────┬───────────┬──────────┬──────────┬───────┬───────┬────────┐ │
│ │ Ngày     │ Giờ  │ Thói quen │ Danh mục │ Kế hoạch │MT     │Thực tế│Trạng thái│ │
│ └──────────┴──────┴───────────┴──────────┴──────────┴───────┴───────┴────────┘ │
│ 124 lượt • Hoàn thành 98 • Bỏ lỡ 20 • Chờ 6 • Tỷ lệ 83,1%                    │
└────────────────────────────────────────────────────────────────────────────┘
```

### frm008_nv_lich_bieu – thời khóa biểu tuần / tháng (F4.4)

Theo hai ảnh mẫu `teams/week.png`, `teams/month.png`. Chọn chế độ ở trên cùng: **[Tuần] [Tháng]**; lọc nhanh theo danh mục.

```
Chế độ TUẦN
┌──────────────┬────────────┬────────────┬────────────┬────────────┬────────────┬────────────┬────────────┐
│ ‹ W49-2026 › │ Thứ hai    │ Thứ ba     │ Thứ tư     │ Thứ năm    │ Thứ sáu    │ Thứ bảy    │ Chủ nhật   │
│ [Hôm nay]    │ 30.11.2026 │ 01.12.2026 │ 02.12.2026 │ 03.12.2026 │ 04.12.2026 │ 05.12.2026 │ 06.12.2026 │
├──────────────┼────────────┼────────────┼────────────┼────────────┼────────────┼────────────┼────────────┤
│ 06:00        │▌Chạy bộ    │            │▌Chạy bộ    │            │▌Chạy bộ    │            │            │
│              │▌06:00–06:30│            │▌18:00–18:30│            │▌06:00–06:30│            │            │
│ 07:00        │▌✔ 35/30 phút│           │            │            │            │            │            │
│   …          │            │            │            │            │            │            │            │
│ 21:00 ───────│▌Đọc sách ──┼── (vạch đỏ = giờ hiện tại)                                               │
│              │▌21:00–21:45│            │▌Đọc sách   │            │▌Đọc sách   │            │            │
└──────────────┴────────────┴────────────┴────────────┴────────────┴────────────┴────────────┴────────────┘
```
- Trục giờ 00:00–24:00, cuộn dọc; mặc định cuộn tới khung giờ sớm nhất có lượt trong tuần.
- Mỗi khối: vạch màu bên trái theo **màu danh mục**; dòng 1 tên thói quen; dòng 2 khung giờ; dòng 3 kết quả/trạng thái (✔ Hoàn thành, ✘ Bỏ lỡ, ◷ Chờ) và kế hoạch.
- Nhờ BR02 (chống trùng lịch), các khối không bao giờ chồng lên nhau.
- Rê chuột: hiện đầy đủ thông tin. Nhấp đúp vào khối của hôm nay hoặc 2 ngày trước: mở nhật ký hôm nay để ghi.

```
Chế độ THÁNG
┌──────────── Tháng 12, 2026 ─────────────┐┌──────────── Thông tin chi tiết – 02/12/2026 ────────────┐
│ (‹)                                (›)  ││ 06:00   Chạy bộ – Sức khỏe                              │
│  T2   T3   T4   T5   T6   T7   CN       ││  │      Kế hoạch: Tháng 12 – rèn luyện                   │
│  30    1    2    3    4    5    6       ││ 06:30   Mục tiêu: 30 phút   Thực tế: 35   ✔ Hoàn thành  │
│  ●    ●   ●●    ●   ●●                  ││                                                         │
│   7    8    9   10   11   12   13       ││ 21:00   Đọc sách – Học tập                              │
│  ●●        ●●        ●●                 ││  │      Mục tiêu: 20 trang  Thực tế: –   ◷ Chờ          │
│  …                                       ││ 21:45                                                   │
└─────────────────────────────────────────┘└─────────────────────────────────────────────────────────┘
```
- Ngày ngoài tháng hiện mờ; hôm nay khoanh tròn đỏ.
- Mỗi ngày có tối đa 3 chấm theo trạng thái các lượt: xanh lá = đã hoàn thành, đỏ = bỏ lỡ, vàng = còn chờ/sắp tới (nhiều lượt thì gộp theo trạng thái).
- Bấm một ngày: khung phải liệt kê các lượt của ngày đó theo giờ, giống ảnh mẫu.

### frm005_bc_dashboard (F5)

```
┌ Báo cáo ───────────────────────────────────────────────────────────────────┐
│ [Hôm nay] [Kế hoạch & thực hiện] [Duy trì thói quen] [Chưa hoàn thành]     │
├────────────────────────────────────────────────────────────────────────────┤
│ Hôm nay:  Tổng 60%  ████████░░░░  Điểm thưởng: 2                           │
│   Sức khỏe 2/3 ███████░░░   Học tập 1/2 █████░░░░░                         │
│ R1: Kỳ [Tuần ▼] Từ [..] Đến [..] Danh mục [..] KH [..] [Lọc][Xóa lọc]       │
│     biểu đồ đường tỷ lệ theo tuần + bảng Kỳ | Đến hạn | Hoàn thành | Tỷ lệ  │
│ R2: biểu đồ cột streak + bảng Thói quen | Streak hiện tại | Dài nhất | Tỷ lệ │
│ R3: bảng Ngày | Thói quen | Danh mục | Mục tiêu | Thực tế | Còn thiếu        │
│                                          [ Xuất Excel ] [ Xuất PDF ]         │
└────────────────────────────────────────────────────────────────────────────┘
```

### frm006_ht_tai_khoan (Admin) và frm007_ht_ho_so

```
┌ Quản lý tài khoản ───────────────────────────┐  ┌ Hồ sơ ──────────────────────┐
│ ┌────────────┬────────────┬────────┬──────┐  │  │ Họ tên [Anna_________]      │
│ │ Đăng nhập  │ Họ tên     │ Vai trò│ Khóa │  │  │ Mật khẩu cũ   [______]      │
│ └────────────┴────────────┴────────┴──────┘  │  │ Mật khẩu mới  [______]      │
│ [Thêm] [Khóa/Mở khóa] [Đặt lại mật khẩu]      │  │ Nhập lại      [______]      │
└──────────────────────────────────────────────┘  │ [Lưu]                       │
                                                  └─────────────────────────────┘
```

Thông báo nhắc (khay hệ thống): *"Sắp đến giờ: Đọc sách 20 trang lúc 21:00 (còn 10 phút)."*

## 7. Quyết định D1 (đã duyệt 30/11/2026)

1. Form con mở **trong vùng giữa của shell, mỗi lần một form**, đúng như wireframe.
2. **Người dùng tự đăng ký** ngay ở form đăng nhập (vai trò Member). Admin vẫn có thể tạo tài khoản trong frm007.
3. Dashboard **"Hôm nay" hiện ngay** trên shell sau khi đăng nhập.
4. Bổ sung frm008: lịch biểu dạng tuần và tháng (như mẫu `teams/week.png`, `teams/month.png`).

## 8. Sơ đồ luồng dữ liệu (DFD)

Kho dữ liệu: D1 = `Users`; D2 = `HabitCategories`, `Habits`; D3 = `Plans`, `PlanHabits`, `PlanHabitWeekdays`; D4 = `HabitOccurrences`; D5 = `DailyJournals`, `JournalEntries`.
Một kho được vẽ lặp lại ở nhiều chỗ để các luồng không cắt nhau. Nguồn: [`diagrams/dfd.tex`](diagrams/dfd.tex).

**Mức khung cảnh**

![DFD mức khung cảnh](diagrams/dfd-0-khung-canh.png)

**Mức đỉnh** – 5 tiến trình trùng 5 nhánh BFD

![DFD mức đỉnh](diagrams/dfd-1-muc-dinh.png)

**Mức dưới đỉnh – F3 Quản lý mục tiêu.** Trước khi ghi lượt mới, F3.2 đọc các khung giờ đã có ở D4 để chặn trùng lịch (BR02).

![DFD F3](diagrams/dfd-2-f3-muc-tieu.png)

**Mức dưới đỉnh – F4 Theo dõi thực hiện.** Đánh dấu trên lịch (F4.2) đi qua đúng luồng ghi của F4.1 nên quy tắc chỉ nằm một chỗ.

![DFD F4](diagrams/dfd-2-f4-thuc-hien.png)

## 9. Sơ đồ hành vi

Nguồn hai sơ đồ tuần tự: [`diagrams/sequence.tex`](diagrams/sequence.tex). Tên thông điệp là tên hàm thật, đặt breakpoint ở hàm đó thì Call Stack khớp thứ tự trên sơ đồ.

**Tuần tự 1 – Kích hoạt mục tiêu (UC03)**: `Frm010_nv_soan_muc_tieu.ActivateAsync` → `PlanService.Activate`. Khung `loop` là `Plan.GenerateSchedule`, khung `alt` là `ScheduleConflictDetector.EnsureNone`.

![Tuần tự kích hoạt mục tiêu](diagrams/sequence-kich-hoat.png)

**Tuần tự 2 – Ghi nhật ký một chạm (UC05)**: `Frm001_nv_tong_quan.Toggle` → `JournalService.Record`. Khung `loop` là `foreach` trong `JournalService.Save`, khung `alt` là ba nhánh của `HabitOccurrence.RecordResult`.

![Tuần tự ghi nhật ký](diagrams/sequence-ghi-nhat-ky.png)

**Trạng thái của mục tiêu (BR08)** – `Plan.AllowedTransitions`; chuyển ngoài sơ đồ → `InvalidStateTransitionException`.

```mermaid
stateDiagram-v2
    state "Nháp" as D
    state "Đang chạy" as A
    state "Hoàn tất" as C
    state "Đã hủy" as X
    [*] --> D
    D --> A : Activate() [≥ 1 thói quen, không trùng giờ]
    D --> X : Cancel()
    A --> C : Complete()
    A --> X : Cancel()
    C --> [*]
    X --> [*]
```
