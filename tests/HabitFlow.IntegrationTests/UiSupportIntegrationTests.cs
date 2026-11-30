using Dapper;
using HabitFlow.BLL;
using HabitFlow.DAL;
using HabitFlow.Domain;
using Microsoft.Data.Sqlite;

namespace HabitFlow.IntegrationTests;

/// <summary>Các thao tác giao diện mới dựa vào: ghi một chạm, tiến độ mục tiêu, bảng thói quen, đặt lịch, xóa, nâng cấp CSDL.</summary>
public class UiSupportIntegrationTests
{
    private static readonly DateOnly Nov1 = new(2026, 11, 1), Nov30 = new(2026, 11, 30);

    private static OccurrenceRecord Today(TestDatabase db, UserSession user, string habit) =>
        db.Reports.Search(user, new OccurrenceFilter(Nov30, Nov30)).Rows.Single(r => r.HabitName == habit);

    [Fact]
    public void IT09_OneTapRecord_KeepsJournalNote_AndAwardsBonusOnlyBeforeDueTime()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        db.Journals.SaveNote(anna, "Ngủ sớm hơn");

        // 12:00: Chạy bộ 06:00 đã qua giờ hẹn → đạt, không thưởng; Đọc sách 21:00 chưa tới giờ → đạt sớm, +1.
        db.Journals.Record(anna, Today(db, anna, "Chạy bộ").Occurrence.Id, 30);
        db.Journals.Record(anna, Today(db, anna, "Đọc sách").Occurrence.Id, 20);

        var run = Today(db, anna, "Chạy bộ").Occurrence;
        var read = Today(db, anna, "Đọc sách").Occurrence;
        Assert.Equal((OccurrenceStatus.Done, 0), (run.Status, run.BonusPoints));
        Assert.Equal((OccurrenceStatus.Done, 1), (read.Status, read.BonusPoints));
        Assert.Equal("Ngủ sớm hơn", db.Journals.GetToday(anna).Note);

        db.Journals.Record(anna, run.Id, 0);   // bỏ đánh dấu: một chạm nữa
        Assert.Equal(OccurrenceStatus.Pending, Today(db, anna, "Chạy bộ").Occurrence.Status);
        Assert.Equal("Ngủ sớm hơn", db.Journals.GetToday(anna).Note);
    }

    [Fact]
    public void IT10_GoalProgress_CountsFutureOccurrences_DailyRowsAddUpToMonth()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");

        // "Tăng tốc cuối năm" 01/11–31/12: Chạy T2/T4/T6 = 13 + 13 = 26; Đọc mỗi ngày = 61;
        // tiếng Anh mỗi 36 giờ từ 01/11 07:00 đến hết 31/12 (1456,98 giờ) = 40 + 1 = 41 → tổng 128.
        // Đã đạt trong tháng 11 = 10 + 22 + 15 = 47; đã đến hạn lúc 30/11 12:00 = 13 + 29 + 20 = 62.
        var goal = db.Reports.Goals(anna).Single(g => g.Plan.Name == "Tăng tốc cuối năm");
        Assert.Equal(128, goal.Total);
        Assert.Equal((62, 47), (goal.Stats.Due, goal.Stats.Done));
        Assert.Equal(36.7m, goal.Percent);
        Assert.Equal(PlanPriority.High, goal.Plan.Priority);

        var days = db.Reports.Daily(anna, Nov1, Nov30);
        Assert.Equal(30, days.Count);
        Assert.Equal((72, 55, 14), (days.Sum(d => d.Stats.Due), days.Sum(d => d.Stats.Done), days.Sum(d => d.Stats.BonusPoints)));
        // 30/11 lúc 12:00: có lịch Chạy bộ 06:00 và Đọc sách 21:00 (2 lượt) nhưng mới 1 lượt đến hạn.
        // Tiến độ trong ngày chia cho 2 (đánh dấu 1 việc = 50%), còn tỷ lệ BR06 chia cho 1.
        Assert.Equal((2, 1), (days[^1].Scheduled, days[^1].Stats.Due));
    }

    [Fact]
    public void IT11_Board_ShowsSchedulesTodayAndStreakPerHabit()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");

        var run = db.Reports.Board(anna).Single(b => b.Habit.Name == "Chạy bộ");
        Assert.Equal("run", run.Habit.Icon);
        Assert.Equal(["T2, T4, T6", "T3, T5, T7"], run.Schedules.Select(s => s.Frequency).Order().ToArray());
        Assert.Single(run.Today);
        Assert.Equal(3, run.Streak.Current);
        // Tuần 30/11–06/12: chỉ lượt 30/11 06:00 đã đến hạn (chưa ghi) → 1 đến hạn, 0 đạt.
        Assert.Equal((1, 0), (run.Week.Due, run.Week.Done));
    }

    [Fact]
    public void IT12_ScheduleHabitIntoActiveGoal_GeneratesFutureOnly_DeleteBlockedOnceUsed()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var habits = new HabitService(db.Work, db.Clock);
        var water = habits.List(anna).Single(h => h.Name == "Uống nước");
        var goal = db.PlanId(anna, "Tăng tốc cuối năm");

        // Thói quen chưa dùng ở kế hoạch nào thì xóa được.
        var temp = habits.Create(anna, water.CategoryId, "Giãn cơ", "phút", 5, "yoga", null);
        habits.Delete(anna, temp.Id);
        Assert.DoesNotContain(habits.List(anna), h => h.Id == temp.Id);

        // "Uống nước" đang lưu trữ → không được đặt lịch; bỏ lưu trữ rồi đặt hằng ngày 12:30
        // từ hôm nay (30/11 12:00) → 30/11..31/12 = 32 lượt, không có lượt quá khứ.
        var daily = new PlanHabitInput(water.Id, 8, new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day), new TimeOnly(12, 30), 10, 5);
        Assert.Throws<BusinessRuleException>(() => db.Plans().ScheduleHabit(anna, goal, daily));
        habits.SetArchived(anna, water.Id, false);
        db.Plans().ScheduleHabit(anna, goal, daily);
        var rows = db.Reports.Search(anna, new OccurrenceFilter(HabitId: water.Id)).Rows;
        Assert.Equal(32, rows.Count);
        Assert.All(rows, r => Assert.True(r.Occurrence.DueAt >= TestDatabase.Noon));

        var ex = Assert.Throws<BusinessRuleException>(() => habits.Delete(anna, water.Id));
        Assert.Equal("BR07", ex.Rule);

        // Bỏ lịch: lượt chưa ghi nhận bị xóa theo UC04.
        db.Plans().UnscheduleHabit(anna, goal, water.Id);
        Assert.Empty(db.Reports.Search(anna, new OccurrenceFilter(HabitId: water.Id)).Rows);
    }

    [Fact]
    public void IT13_OldDatabaseFile_IsUpgradedInPlace_KeepingRows()
    {
        var path = Path.Combine(Path.GetTempPath(), "habitflow-tests", $"{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            // Lược đồ phiên bản 1: không có Icon, Description, Priority; user_version = 0.
            using (var old = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                old.Open();
                old.Execute("""
                    CREATE TABLE Users (UserId INTEGER PRIMARY KEY);
                    CREATE TABLE Habits (HabitId INTEGER PRIMARY KEY, Name TEXT NOT NULL);
                    CREATE TABLE Plans (PlanId INTEGER PRIMARY KEY, Name TEXT NOT NULL);
                    INSERT INTO Habits (Name) VALUES ('Chạy bộ');
                    INSERT INTO Plans (Name) VALUES ('Cũ');
                    """);
            }

            var database = new SqliteDatabase(path);
            Assert.False(database.EnsureCreated());
            Assert.False(database.EnsureCreated());   // chạy lại không lỗi (đã ở phiên bản mới)

            using var connection = database.Open();
            Assert.Equal(SqliteDatabase.SchemaVersion, connection.ExecuteScalar<int>("PRAGMA user_version"));
            Assert.Equal("star", connection.ExecuteScalar<string>("SELECT Icon FROM Habits WHERE Name = 'Chạy bộ'"));
            Assert.Equal("Medium", connection.ExecuteScalar<string>("SELECT Priority FROM Plans"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
