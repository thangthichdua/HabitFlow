# Dữ liệu mẫu và kết quả tính thủ công

Nguồn: `src/HabitFlow.DAL/DemoDataSeeder.cs`. Dữ liệu được tạo bằng cách **mô phỏng người dùng thao tác qua các Service** (đồng hồ giả chạy từ 20/08/2026 đến 27/11/2026), nên mọi bản ghi đều được kiểm tra qua các quy tắc nghiệp vụ. Mốc tham chiếu: **Thứ Hai 30/11/2026, 12:00**. Khi ứng dụng nạp dữ liệu vào ngày khác, mọi mốc được tịnh tiến cùng số ngày; đáp án dưới đây đúng với mốc tham chiếu (integration test `IT04` dùng đúng mốc này).

## Tài khoản demo

| Tên đăng nhập | Mật khẩu | Vai trò | Ghi chú |
|---------------|----------|---------|---------|
| `admin` | `Admin@123` | Admin | Chỉ quản trị tài khoản, không xem dữ liệu cá nhân |
| `anna` | `Anna@123` | Member | Người dùng chính của demo |
| `binh` | `Binh@123` | Member | Hồ sơ thứ hai, chứng minh dữ liệu cô lập theo UserId |

## Nội dung của `anna`

- Danh mục: Sức khỏe, Học tập, Tinh thần. Thói quen: Chạy bộ (phút), Đọc sách (trang), Học tiếng Anh (phút), Thiền (phút), Uống nước (ly, **đã lưu trữ**).
- **Khởi động mùa thu** 01/09–31/10 – *Hoàn tất*: Chạy bộ mỗi ngày 06:00 (30 phút), Thiền mỗi ngày 22:00 (10 phút).
- **Tăng tốc cuối năm** 01/11–31/12 – *Đang chạy*: Chạy bộ T2/T4/T6 06:00 (30 phút); Đọc sách mỗi ngày 21:00 (20 trang); Học tiếng Anh **mỗi 1,5 ngày** từ 07:00 (30 phút).
- **Thử thách thiền 21 ngày** 01/11–21/11 – *Đã hủy* lúc 12:00 ngày 10/11: Thiền mỗi ngày 05:30 (15 phút). Lượt từ 11/11 bị xóa vì chưa ghi nhận; lịch sử 01–10/11 giữ nguyên.
- **Tháng 1 – giữ nhịp** 01/01–31/01/2027 – *Nháp*: Chạy bộ T3/T5/T7, Thiền ngày 1 hằng tháng.

## Quy luật mô phỏng mỗi lượt

`i` = thứ tự lượt trong cùng thói quen của cùng kế hoạch, tính từ 0 theo thời gian.

| Điều kiện (xét theo thứ tự) | Hành vi |
|------------------------------|---------|
| `i % 5 == 3` | **Không đạt.** `i` chẵn: ghi một nửa mục tiêu lúc giờ hẹn + 30 phút; `i` lẻ: không ghi. |
| `i % 6 == 5` | Ghi một nửa lúc giờ hẹn + 30 phút, **hôm sau 08:00 ghi bù đủ** → lượt nằm ở 2 nhật ký (n–n), không thưởng. |
| `i % 4 == 0` | Đạt **trước giờ hẹn 15 phút** → +1 điểm thưởng. |
| còn lại | Đạt sau giờ hẹn 30 phút. |

Chỉ mô phỏng các lượt đến ngày 27/11. Lượt 28/11 và 29/11 để trống (vẫn **Chờ**, xuất hiện ở dòng "ghi bù" trong nhật ký hôm nay); lượt 30/11 để demo ghi hôm nay. Khi mở app, các lượt chưa đạt có ngày ≤ 27/11 được chốt **Bỏ lỡ** (quá 2 ngày ghi bù).

## Liệt kê lượt tháng 11 của `anna` (đến 30/11 12:00)

**Chạy bộ (T2/T4/T6 06:00)** – tháng 11/2026: T2 = 2, 9, 16, 23, 30; T4 = 4, 11, 18, 25; T6 = 6, 13, 20, 27.

| i | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 |
|---|---|---|---|---|---|---|---|---|---|---|----|----|----|
| Ngày | 2 | 4 | 6 | 9 | 11 | 13 | 16 | 18 | 20 | 23 | 25 | 27 | 30 |
| Kết quả | ✔★ | ✔ | ✔ | ✘ | ✔★ | ✔↻ | ✔ | ✔ | ✘ | ✔ | ✔ | ✔↻ | ◷ |

**Đọc sách (21:00 mỗi ngày)** – i = ngày − 1. Không đạt: i = 3, 8, 13, 18, 23 (ngày 4, 9, 14, 19, 24). Ghi bù: i = 5, 11, 17 (ngày 6, 12, 18). Thưởng: i = 0, 4, 12, 16, 20, 24. Ngày 28, 29: chờ; ngày 30 lúc 21:00 chưa đến hạn.

**Học tiếng Anh (mỗi 1,5 ngày từ 01/11 07:00)** – lượt k rơi vào 07:00 ngày 1 + 3j (k = 2j) và 19:00 ngày 2 + 3j (k = 2j + 1):

| k | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 |
|---|---|---|---|---|---|---|---|---|---|---|----|----|----|----|----|----|----|----|----|----|
| Ngày | 1 | 2 | 4 | 5 | 7 | 8 | 10 | 11 | 13 | 14 | 16 | 17 | 19 | 20 | 22 | 23 | 25 | 26 | 28 | 29 |
| Kết quả | ✔★ | ✔ | ✔ | ✘ | ✔★ | ✔↻ | ✔ | ✔ | ✘ | ✔ | ✔ | ✔↻ | ✔★ | ✘ | ✔ | ✔ | ✔★ | ✔↻ | ◷ | ◷ |

**Thiền (kế hoạch đã hủy, 05:30 ngày 1–10)** – i = ngày − 1. Không đạt: i = 3, 8. Ghi bù: i = 5. Thưởng: i = 0, 4.

✔ đạt · ★ có thưởng · ↻ ghi bù hôm sau · ✘ bỏ lỡ · ◷ còn chờ

## Đáp án báo cáo (lọc 01/11–30/11/2026, xem lúc 30/11 12:00)

**R1 – theo tháng (Tháng 11/2026)**

| Thói quen | Đến hạn | Hoàn thành | Thưởng |
|-----------|--------:|-----------:|-------:|
| Chạy bộ | 13 | 10 | 2 |
| Đọc sách | 29 | 22 | 6 |
| Học tiếng Anh | 20 | 15 | 4 |
| Thiền | 10 | 8 | 2 |
| **Tổng** | **72** | **55** | **14** |

Tỷ lệ = 55 / 72 = 0,76388… → **76,4%**.

**R1 – tuần W48-2026 (23/11–29/11)**: Chạy bộ 3/3 (23, 25, 27); Đọc sách 4/7 (đạt 23, 25, 26, 27; bỏ lỡ 24; chờ 28, 29); Học tiếng Anh 3/5 (đạt 23, 25, 26; chờ 28, 29). Tổng **15 đến hạn, 10 hoàn thành, 66,7%**, thưởng **2** (Đọc sách 24/11, Học tiếng Anh 25/11).

**R2 – mức duy trì** (lượt chờ còn trong hạn ghi bù không làm đứt chuỗi):

| Thói quen | Streak hiện tại | Streak dài nhất | Hoàn thành / đến hạn | Tỷ lệ |
|-----------|----------------:|----------------:|---------------------:|------:|
| Chạy bộ | 3 (i 9–11) | 4 (i 4–7) | 10 / 13 | 76,9% |
| Đọc sách | 3 (i 24–26) | 4 (ví dụ i 4–7) | 22 / 29 | 75,9% |
| Học tiếng Anh | 4 (k 14–17) | 4 | 15 / 20 | 75,0% |
| Thiền | 1 (i 9) | 4 (i 4–7) | 8 / 10 | 80,0% |

**R3 – lượt chưa hoàn thành**: 72 − 55 = **17 dòng** (12 bỏ lỡ + 5 còn chờ: Chạy bộ 30/11, Đọc sách 28/11 và 29/11, Học tiếng Anh 28/11 và 29/11). Ví dụ: Đọc sách 09/11 (i = 8, ghi 10/20 trang) → còn thiếu **10**; Đọc sách 14/11 (i = 13, không ghi) → còn thiếu **20**.
