using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.DAL;

/// <summary>
/// Dữ liệu mẫu: mô phỏng người dùng thật thao tác qua chính các Service (đồng hồ giả chạy từ 08/2026 đến 27/11/2026),
/// nên mọi bản ghi đều đã qua quy tắc nghiệp vụ. Mốc tham chiếu 30/11/2026; khi nạp vào ngày khác, mọi mốc được dời
/// cùng một số ngày để "hôm nay" luôn có dữ liệu. Đáp án tính tay: docs/DapAnDuLieuMau.md.
/// Quy luật mỗi lượt (i = thứ tự lượt trong cùng thói quen của kế hoạch, từ 0):
///   i % 5 == 3 → không đạt (i chẵn: ghi một nửa mục tiêu; i lẻ: không ghi);
///   còn lại, i % 6 == 5 → ghi một nửa rồi hôm sau 08:00 ghi bù đủ (một lượt nằm ở 2 nhật ký);
///   còn lại, i % 4 == 0 → đạt trước giờ hẹn 15 phút (có thưởng); còn lại đạt sau giờ hẹn 30 phút.
/// Chỉ mô phỏng các lượt đến ngày 27/11; lượt 28–30/11 để trống cho demo ghi bù / ghi hôm nay.
/// </summary>
public sealed class DemoDataSeeder(IUnitOfWorkFactory unitOfWork, IPasswordHasher hasher, RecurrenceRuleFactory rules)
{
    public static readonly DateOnly ReferenceDay = new(2026, 11, 30);
    public const string AdminPassword = "Admin@123";
    public const string AnnaPassword = "Anna@123";
    public const string BinhPassword = "Binh@123";

    private static readonly DayOfWeek[] MonWedFri = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
    private static readonly DayOfWeek[] TueThuSat = [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday];

    public void Seed(DateOnly today)
    {
        var offset = today.DayNumber - ReferenceDay.DayNumber;
        DateTime At(int year, int month, int day, int hour = 0, int minute = 0) => new DateTime(year, month, day, hour, minute, 0).AddDays(offset);
        DateOnly Day(int year, int month, int day) => new DateOnly(year, month, day).AddDays(offset);

        var clock = new SimulatedClock();
        var auth = new AuthService(unitOfWork, hasher, clock);
        var categories = new CategoryService(unitOfWork);
        var habits = new HabitService(unitOfWork, clock);
        var plans = new PlanService(unitOfWork, clock, rules);
        var journals = new JournalService(unitOfWork, clock);
        var events = new List<(DateTime At, Action Run)>();

        clock.Now = At(2026, 8, 20, 9);
        using (var work = unitOfWork.Begin())
        {
            var (hash, salt) = hasher.Hash(AdminPassword);
            work.Users.Add(new User("admin", "Quản trị hệ thống", UserRole.Admin, hash, salt, clock.Now));
            work.Commit();
        }

        // ---- anna: người dùng chính của demo ----
        clock.Now = At(2026, 8, 25, 20);
        var anna = auth.Register("anna", "Nguyễn Thị An", AnnaPassword, AnnaPassword);
        var health = categories.Create(anna, "Sức khỏe", "#2FA66A");
        var study = categories.Create(anna, "Học tập", "#3B82F6");
        var mind = categories.Create(anna, "Tinh thần", "#8B5CF6");
        var run = habits.Create(anna, health.Id, "Chạy bộ", "phút", 30, "run", "Chạy nhẹ buổi sáng để tỉnh táo cả ngày");
        var water = habits.Create(anna, health.Id, "Uống nước", "ly", 8, "water", "Đủ 8 ly mỗi ngày");
        var read = habits.Create(anna, study.Id, "Đọc sách", "trang", 20, "book", "Đọc trước khi ngủ, không dùng điện thoại");
        var english = habits.Create(anna, study.Id, "Học tiếng Anh", "phút", 30, "language", "Luyện nghe và từ vựng cho kỳ thi IELTS");
        var meditate = habits.Create(anna, mind.Id, "Thiền", "phút", 10, "yoga", "Thở sâu, thả lỏng sau một ngày làm việc");
        habits.SetArchived(anna, water.Id, true);

        clock.Now = At(2026, 8, 28, 21);
        var autumn = plans.SaveDraft(anna, new PlanInput(null, "Khởi động mùa thu", Day(2026, 9, 1), Day(2026, 10, 31),
            "Tạo nền: chạy bộ buổi sáng, thiền buổi tối",
            [Every(run.Id, 30, 1, IntervalUnit.Day, 6, 0, 30, 15), Every(meditate.Id, 10, 1, IntervalUnit.Day, 22, 0, 10, 10)],
            PlanPriority.Medium));
        clock.Now = At(2026, 9, 1, 5);
        plans.Activate(anna, autumn);

        clock.Now = At(2026, 10, 30, 20);
        var yearEnd = plans.SaveDraft(anna, new PlanInput(null, "Tăng tốc cuối năm", Day(2026, 11, 1), Day(2026, 12, 31),
            "Giữ thể lực và tăng tốc tiếng Anh trước kỳ thi tháng 1",
        [
            Weekly(run.Id, 30, MonWedFri, 6, 0, 30, 15),
            Every(read.Id, 20, 1, IntervalUnit.Day, 21, 0, 45, 10),
            Every(english.Id, 30, 1.5m, IntervalUnit.Day, 7, 0, 30, null)
        ], PlanPriority.High));
        var challenge = plans.SaveDraft(anna, new PlanInput(null, "Thử thách thiền 21 ngày", Day(2026, 11, 1), Day(2026, 11, 21), null,
            [Every(meditate.Id, 15, 1, IntervalUnit.Day, 5, 30, 15, null)], PlanPriority.Low));
        clock.Now = At(2026, 11, 1, 5);
        plans.Activate(anna, yearEnd);
        plans.Activate(anna, challenge);

        clock.Now = At(2026, 11, 25, 21);
        plans.SaveDraft(anna, new PlanInput(null, "Tháng 1 – giữ nhịp", Day(2027, 1, 1), Day(2027, 1, 31), "Bản nháp, chưa kích hoạt",
        [
            Weekly(run.Id, 35, TueThuSat, 6, 0, 35, 15),
            new PlanHabitInput(meditate.Id, 15, new RecurrenceSpec(MonthlyDayRecurrence.KindKey, MonthDay: 1), new TimeOnly(7, 30), 15, null)
        ], PlanPriority.Medium));

        events.Add((At(2026, 10, 31, 23, 30), () => plans.Complete(anna, autumn)));
        events.Add((At(2026, 11, 10, 12), () => plans.Cancel(anna, challenge)));
        AddRecordingEvents(events, journals, anna, At(2026, 11, 10, 12), challenge, Day(2026, 11, 27));
        AddRecordingEvents(events, journals, anna, null, null, Day(2026, 11, 27));

        // ---- binh: hồ sơ thứ hai, dùng để chứng minh dữ liệu cô lập theo UserId ----
        clock.Now = At(2026, 11, 14, 19);
        var binh = auth.Register("binh", "Trần Văn Bình", BinhPassword, BinhPassword);
        var work2 = categories.Create(binh, "Công việc", "#F59E0B");
        var planning = habits.Create(binh, work2.Id, "Lập kế hoạch ngày", "lần", 1, "target", "Viết 3 việc quan trọng nhất mỗi sáng");
        var discipline = plans.SaveDraft(binh, new PlanInput(null, "Kỷ luật công việc", Day(2026, 11, 15), Day(2026, 12, 31), null,
            [Every(planning.Id, 1, 1, IntervalUnit.Day, 8, 0, 15, 5)]));
        clock.Now = At(2026, 11, 15, 7);
        plans.Activate(binh, discipline);
        AddRecordingEvents(events, journals, binh, null, null, Day(2026, 11, 27));

        foreach (var (at, runEvent) in events.OrderBy(e => e.At))
        {
            clock.Now = at;
            runEvent();
        }
        return;

        void AddRecordingEvents(List<(DateTime, Action)> list, JournalService journal, UserSession who,
            DateTime? until, int? onlyPlan, DateOnly lastDay)
        {
            List<OccurrenceRecord> records;
            using (var work = unitOfWork.Begin())
                records = work.Occurrences.Search(who.UserId, new OccurrenceFilter(To: lastDay, PlanId: onlyPlan)).ToList();
            if (onlyPlan is null)
                records.RemoveAll(r => r.PlanId == challenge);
            foreach (var series in records.GroupBy(r => r.Occurrence.PlanHabitId))
            {
                var index = 0;
                foreach (var record in series.OrderBy(r => r.Occurrence.DueAt))
                {
                    var i = index++;
                    var o = record.Occurrence;
                    if (until is not null && o.DueAt > until)
                        continue;
                    var half = decimal.Floor(o.TargetSnapshot / 2);
                    void Save(DateTime at, decimal value) =>
                        list.Add((at, () => journal.SaveToday(who, null, [new JournalEntryInput(o.Id, value)])));
                    if (i % 5 == 3)
                    {
                        if (i % 2 == 0) Save(o.DueAt.AddMinutes(30), half);
                    }
                    else if (i % 6 == 5)
                    {
                        Save(o.DueAt.AddMinutes(30), half);
                        Save(o.DueAt.Date.AddDays(1).AddHours(8), o.TargetSnapshot);
                    }
                    else
                    {
                        Save(i % 4 == 0 ? o.DueAt.AddMinutes(-15) : o.DueAt.AddMinutes(30), o.TargetSnapshot);
                    }
                }
            }
        }
    }

    private static PlanHabitInput Every(int habitId, decimal target, decimal every, IntervalUnit unit, int hour, int minute,
        int duration, int? reminder) =>
        new(habitId, target, new RecurrenceSpec(IntervalRecurrence.KindKey, every, unit), new TimeOnly(hour, minute), duration, reminder);

    private static PlanHabitInput Weekly(int habitId, decimal target, DayOfWeek[] days, int hour, int minute, int duration, int? reminder) =>
        new(habitId, target, new RecurrenceSpec(WeekdayRecurrence.KindKey, Weekdays: days), new TimeOnly(hour, minute), duration, reminder);

    private sealed class SimulatedClock : IClock
    {
        public DateTime Now { get; set; }
    }
}
