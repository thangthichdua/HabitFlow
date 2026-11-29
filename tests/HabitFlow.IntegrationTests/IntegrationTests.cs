using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.IntegrationTests;

/// <summary>Kiểm thử tích hợp trên CSDL SQLite thật + dữ liệu mẫu (đáp án tính tay: docs/DapAnDuLieuMau.md).</summary>
public class IntegrationTests
{
    private static readonly DateOnly Nov1 = new(2026, 11, 1), Nov30 = new(2026, 11, 30);

    [Fact]
    public void IT01_Seed_FillsAllNineTablesAcrossThreeMonthsWithEveryStatus()
    {
        using var db = new TestDatabase();
        db.Reports.Search(db.Session("anna"), new OccurrenceFilter());   // chốt Bỏ lỡ như khi mở app

        string[] tables = ["Users", "HabitCategories", "Habits", "Plans", "PlanHabits", "PlanHabitWeekdays",
            "HabitOccurrences", "DailyJournals", "JournalEntries"];
        var counts = tables.ToDictionary(t => t, t => db.Scalar<int>($"SELECT COUNT(*) FROM {t}"));

        Assert.All(counts, c => Assert.True(c.Value > 0, $"Bảng {c.Key} rỗng"));
        Assert.True(counts.Values.Sum() >= 150, $"Chỉ có {counts.Values.Sum()} bản ghi");
        Assert.Equal(4, db.Scalar<int>("SELECT COUNT(DISTINCT Status) FROM Plans"));
        Assert.Equal(3, db.Scalar<int>("SELECT COUNT(DISTINCT Status) FROM HabitOccurrences"));
        Assert.Equal("2026-09-01", db.Scalar<string>("SELECT MIN(JournalDate) FROM DailyJournals"));
        Assert.True(db.Scalar<int>("SELECT COUNT(*) FROM (SELECT OccurrenceId FROM JournalEntries GROUP BY OccurrenceId HAVING COUNT(*) > 1)") > 0,
            "Không có lượt nào nằm ở 2 nhật ký (n-n)");
    }

    [Fact]
    public void IT02_ActivatePlan_WritesPlanStatusAndAllOccurrencesTogether()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var draft = db.PlanId(anna, "Tháng 1 – giữ nhịp");

        db.Plans().Activate(anna, draft);

        // T3/T5/T7 tháng 1/2027: 5,7,9,12,14,16,19,21,23,26,28,30 + Thứ Bảy 2 = 13 lượt; ngày 1 hằng tháng: 1 lượt.
        Assert.Equal("Active", db.Scalar<string>("SELECT Status FROM Plans WHERE PlanId = @draft", new { draft }));
        Assert.Equal(14, db.Scalar<int>(
            "SELECT COUNT(*) FROM HabitOccurrences o JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId WHERE ph.PlanId = @draft", new { draft }));
        Assert.Equal(3, db.Scalar<int>(
            "SELECT COUNT(*) FROM PlanHabitWeekdays w JOIN PlanHabits ph ON ph.PlanHabitId = w.PlanHabitId WHERE ph.PlanId = @draft", new { draft }));
    }

    [Fact]
    public void IT03_FailureMidActivation_RollsBackPlanStatusAndPartialOccurrences()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var draft = db.PlanId(anna, "Tháng 1 – giữ nhịp");
        var before = db.Scalar<int>("SELECT COUNT(*) FROM HabitOccurrences");

        var faulty = db.Plans(new FaultyUnitOfWorkFactory(db.Work, failAfter: 5));
        Assert.Throws<InvalidOperationException>(() => faulty.Activate(anna, draft));

        Assert.Equal("Draft", db.Scalar<string>("SELECT Status FROM Plans WHERE PlanId = @draft", new { draft }));
        Assert.Equal(before, db.Scalar<int>("SELECT COUNT(*) FROM HabitOccurrences"));
    }

    [Fact]
    public void IT04_Reports_MatchHandComputedAnswerKey()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var november = new ReportFilter(Nov1, Nov30);

        var month = db.Reports.PlanVsActual(anna, november, ReportPeriod.Month).Single();
        var week48 = db.Reports.PlanVsActual(anna, november, ReportPeriod.Week).Single(r => r.Label.StartsWith("W48-2026"));
        var retention = db.Reports.Retention(anna, november).ToDictionary(r => r.HabitName);
        var incomplete = db.Reports.Incomplete(anna, november);

        Assert.Equal(new CompletionStats(72, 55, 14), month.Stats);
        Assert.Equal(76.4m, month.Stats.Rate);
        Assert.Equal("W48-2026 (23/11–29/11)", week48.Label);
        Assert.Equal(new CompletionStats(15, 10, 2), week48.Stats);
        Assert.Equal((new StreakResult(3, 4), 10, 13), (retention["Chạy bộ"].Streak, retention["Chạy bộ"].Stats.Done, retention["Chạy bộ"].Stats.Due));
        Assert.Equal((new StreakResult(3, 4), 22, 29), (retention["Đọc sách"].Streak, retention["Đọc sách"].Stats.Done, retention["Đọc sách"].Stats.Due));
        Assert.Equal((new StreakResult(4, 4), 15, 20), (retention["Học tiếng Anh"].Streak, retention["Học tiếng Anh"].Stats.Done, retention["Học tiếng Anh"].Stats.Due));
        Assert.Equal((new StreakResult(1, 4), 8, 10), (retention["Thiền"].Streak, retention["Thiền"].Stats.Done, retention["Thiền"].Stats.Due));
        Assert.Equal(17, incomplete.Count);
        decimal MissingOn(int day) => incomplete.Single(r => r.Record.HabitName == "Đọc sách" && r.Record.Occurrence.DueAt == new DateTime(2026, 11, day, 21, 0, 0)).Missing;
        Assert.Equal(10m, MissingOn(9));    // i = 8: ghi 10/20 trang
        Assert.Equal(20m, MissingOn(14));   // i = 13: không ghi
    }

    [Fact]
    public void IT05_Service_BlocksCrossUserAndAdminAccess_EvenWithoutUi()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var binh = db.Session("binh");
        var admin = db.Auth.Login("admin", "Admin@123");
        var annasPlan = db.PlanId(anna, "Tăng tốc cuối năm");
        var annasOccurrence = db.Scalar<int>(
            "SELECT o.OccurrenceId FROM HabitOccurrences o JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId WHERE ph.PlanId = @annasPlan AND o.DueAt LIKE '2026-11-30%'",
            new { annasPlan });

        Assert.Throws<AuthorizationException>(() => db.Plans().Cancel(binh, annasPlan));
        Assert.Throws<AuthorizationException>(() => db.Journals.SaveToday(binh, null, [new JournalEntryInput(annasOccurrence, 30)]));
        Assert.Throws<AuthorizationException>(() => db.Categories.List(admin));
        Assert.All(db.Reports.Search(binh, new OccurrenceFilter()).Rows, r => Assert.Equal("Lập kế hoạch ngày", r.HabitName));
        Assert.Equal("Active", db.Scalar<string>("SELECT Status FROM Plans WHERE PlanId = @annasPlan", new { annasPlan }));
    }

    [Fact]
    public void IT06_UpdateActivePlan_KeepsHistoryAndRegeneratesOnlyFuture()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var plan = db.Plans().Get(anna, db.PlanId(anna, "Tăng tốc cuối năm"));
        var inputs = plan.Habits.Select(h => new PlanHabitInput(h.HabitId, h.TargetValue, h.Rule.ToSpec(), h.StartTime,
            h.DurationMinutes, h.ReminderMinutesBefore)).ToList();
        var readId = db.Scalar<int>("SELECT HabitId FROM Habits WHERE Name = 'Đọc sách'");
        var readIndex = inputs.FindIndex(i => i.HabitId == readId);
        inputs[readIndex] = inputs[readIndex] with { TargetValue = 25 };
        const string targets =
            "SELECT o.TargetSnapshot FROM HabitOccurrences o JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId WHERE ph.PlanId = @PlanId AND ph.HabitId = @readId AND o.DueAt {0} '2026-11-30 12:00:00' GROUP BY o.TargetSnapshot";
        var futureCount = db.Scalar<int>(
            "SELECT COUNT(*) FROM HabitOccurrences o JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId WHERE ph.PlanId = @Id AND o.DueAt >= '2026-11-30 12:00:00'", plan);

        db.Plans().UpdateActive(anna, new PlanInput(plan.Id, plan.Name, plan.StartDate, plan.EndDate, plan.Note, inputs));

        Assert.Equal(20m, db.Scalar<decimal>(string.Format(targets, "<"), new { PlanId = plan.Id, readId }));
        Assert.Equal(25m, db.Scalar<decimal>(string.Format(targets, ">="), new { PlanId = plan.Id, readId }));
        Assert.Equal(futureCount, db.Scalar<int>(
            "SELECT COUNT(*) FROM HabitOccurrences o JOIN PlanHabits ph ON ph.PlanHabitId = o.PlanHabitId WHERE ph.PlanId = @Id AND o.DueAt >= '2026-11-30 12:00:00'", plan));
    }

    [Fact]
    public void IT08_OccurrenceInTwoJournals_EffectiveResultIsLatest_EachJournalKeepsItsOwnValue()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");
        var nov6 = new DateOnly(2026, 11, 6);

        // Đọc sách 06/11 là lượt i = 5: ghi 10 trang lúc 21:30 ngày 06/11, ghi bù đủ 20 trang lúc 08:00 ngày 07/11.
        var record = db.Reports.Search(anna, new OccurrenceFilter(nov6, nov6)).Rows.Single(r => r.HabitName == "Đọc sách");
        var firstJournal = db.Journals.GetJournal(anna, nov6).Rows.Single(r => r.Record.Occurrence.Id == record.Occurrence.Id);
        var secondJournal = db.Journals.GetJournal(anna, nov6.AddDays(1)).Rows.Single(r => r.Record.Occurrence.Id == record.Occurrence.Id);

        Assert.Equal((20m, OccurrenceStatus.Done, 0), (record.Occurrence.ActualValue, record.Occurrence.Status, record.Occurrence.BonusPoints));
        Assert.Equal((10m, false), (firstJournal.EnteredValue, firstJournal.IsCatchUp));
        Assert.Equal((20m, true), (secondJournal.EnteredValue, secondJournal.IsCatchUp));
    }

    [Fact]
    public void IT07_TodaysJournal_TakesCatchUpRow_AndPasswordsAreHashed()
    {
        using var db = new TestDatabase();
        var anna = db.Session("anna");

        var today = db.Journals.GetToday(anna);
        var saturday = today.Rows.Single(r => r.IsCatchUp && r.Record.HabitName == "Đọc sách" && r.Record.Occurrence.DueDate == new DateOnly(2026, 11, 28));
        db.Journals.SaveToday(anna, "Ghi bù tối thứ Bảy", [new JournalEntryInput(saturday.Record.Occurrence.Id, 20)]);
        var after = db.Journals.GetToday(anna).Rows.Single(r => r.Record.Occurrence.Id == saturday.Record.Occurrence.Id);

        Assert.Equal((OccurrenceStatus.Done, 0, 20m), (after.Record.Occurrence.Status, after.Record.Occurrence.BonusPoints, after.EnteredValue));
        Assert.Equal("2026-11-30", db.Scalar<string>(
            "SELECT j.JournalDate FROM JournalEntries e JOIN DailyJournals j ON j.JournalId = e.JournalId WHERE e.OccurrenceId = @Id",
            new { saturday.Record.Occurrence.Id }));
        Assert.Equal(0, db.Scalar<int>("SELECT COUNT(*) FROM Users WHERE PasswordHash IN ('Admin@123', 'Anna@123', 'Binh@123')"));
        Assert.Equal(3, db.Scalar<int>("SELECT COUNT(DISTINCT PasswordSalt) FROM Users"));
    }
}
