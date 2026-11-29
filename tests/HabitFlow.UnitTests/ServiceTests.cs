using HabitFlow.BLL;
using HabitFlow.Domain;
using NSubstitute;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>Unit test tầng Service với repository giả (NSubstitute) và đồng hồ giả: chạy không cần CSDL.</summary>
public class ServiceTests
{
    private sealed class FakeClock(DateTime now) : IClock
    {
        public DateTime Now { get; } = now;
    }

    /// <summary>Unit of Work giả: mỗi repository là một Mock để Arrange dữ liệu và Assert lời gọi.</summary>
    private sealed class FakeWork
    {
        public IUnitOfWorkFactory Factory { get; } = Substitute.For<IUnitOfWorkFactory>();
        public IUnitOfWork Work { get; } = Substitute.For<IUnitOfWork>();
        public IUserRepository Users { get; } = Substitute.For<IUserRepository>();
        public ICategoryRepository Categories { get; } = Substitute.For<ICategoryRepository>();
        public IHabitRepository Habits { get; } = Substitute.For<IHabitRepository>();
        public IPlanRepository Plans { get; } = Substitute.For<IPlanRepository>();
        public IOccurrenceRepository Occurrences { get; } = Substitute.For<IOccurrenceRepository>();
        public IJournalRepository Journals { get; } = Substitute.For<IJournalRepository>();

        public FakeWork()
        {
            Factory.Begin().Returns(Work);
            Work.Users.Returns(Users);
            Work.Categories.Returns(Categories);
            Work.Habits.Returns(Habits);
            Work.Plans.Returns(Plans);
            Work.Occurrences.Returns(Occurrences);
            Work.Journals.Returns(Journals);
            Occurrences.Search(default, default!).ReturnsForAnyArgs([]);
        }
    }

    private static readonly UserSession Anna = new(1, "anna", "Anna", UserRole.Member);
    private static readonly UserSession Binh = new(2, "binh", "Bình", UserRole.Member);
    private static readonly UserSession Admin = new(9, "admin", "Admin", UserRole.Admin);
    private static readonly DateTime Now = At(2026, 11, 30, 12);

    private static OccurrenceRecord Record(HabitOccurrence occurrence, string habit = "Đọc sách", int planId = 1) =>
        new(occurrence, planId, "Tháng 12", PlanStatus.Active, 1, habit, "trang", 1, "Học tập", "#1565C0", 45, 10);

    [Fact]
    public void SV01_Login_FifthWrongPassword_LocksAndPersistsUser()
    {
        var fake = new FakeWork();
        var user = new User("anna", "Anna", UserRole.Member, "h", "s", Now);
        fake.Users.FindByUsername("anna").Returns(user);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify(default!, default!, default!).ReturnsForAnyArgs(false);
        var auth = new AuthService(fake.Factory, hasher, new FakeClock(Now));

        for (var i = 0; i < User.MaxFailedLogins; i++)
            Assert.Throws<AuthorizationException>(() => auth.Login("anna", "sai"));

        Assert.True(user.IsLocked);
        fake.Users.Received(User.MaxFailedLogins).Update(user);
    }

    [Fact]
    public void SV02_Login_UnknownUser_GivesSameMessageAsWrongPassword()
    {
        var fake = new FakeWork();
        fake.Users.FindByUsername("anna").Returns(new User("anna", "Anna", UserRole.Member, "h", "s", Now));
        var hasher = Substitute.For<IPasswordHasher>();
        var auth = new AuthService(fake.Factory, hasher, new FakeClock(Now));

        var unknown = Assert.Throws<AuthorizationException>(() => auth.Login("khong_ton_tai", "x"));
        var wrong = Assert.Throws<AuthorizationException>(() => auth.Login("anna", "x"));

        Assert.Equal(wrong.Message, unknown.Message);
    }

    [Fact]
    public void SV03_Activate_ConflictWithAnotherActivePlan_SavesNothing()
    {
        var fake = new FakeWork();
        var plan = Make.Plan(PlanStatus.Draft, PlanHabit(habitId: 1, hour: 21, duration: 45));
        fake.Plans.FindById(1).Returns(plan);
        fake.Habits.FindById(1).Returns(Habit.Restore(1, 1, 1, "Đọc sách", "trang", 20, false, Now));
        var english = Occurrence(At(2026, 12, 7, 21, 30), id: 50);
        fake.Occurrences.Search(1, Arg.Any<OccurrenceFilter>()).Returns([Record(english, "Học tiếng Anh", planId: 2)]);
        var service = new PlanService(fake.Factory, new FakeClock(Now), RecurrenceRuleFactory.CreateDefault());

        var error = Assert.Throws<ScheduleConflictException>(() => service.Activate(Anna, 1));

        Assert.Contains("Học tiếng Anh", error.Message);
        fake.Occurrences.DidNotReceiveWithAnyArgs().AddRange(default!);
        fake.Work.DidNotReceive().Commit();
    }

    [Fact]
    public void SV04_Cancel_OtherUsersPlan_IsBlockedAtService()
    {
        var fake = new FakeWork();
        fake.Plans.FindById(1).Returns(Make.Plan(PlanStatus.Active, PlanHabit()));   // kế hoạch của UserId = 1
        var service = new PlanService(fake.Factory, new FakeClock(Now), RecurrenceRuleFactory.CreateDefault());

        Assert.Throws<AuthorizationException>(() => service.Cancel(Binh, 1));

        fake.Plans.DidNotReceiveWithAnyArgs().Update(default!);
        fake.Work.DidNotReceive().Commit();
    }

    [Fact]
    public void SV05_SaveToday_OccurrenceNotOwned_RejectsWholeJournal()
    {
        var fake = new FakeWork();
        fake.Occurrences.FindByIds(2, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);
        var service = new JournalService(fake.Factory, new FakeClock(Now));

        Assert.Throws<AuthorizationException>(() => service.SaveToday(Binh, null, [new JournalEntryInput(7, 20)]));

        fake.Journals.DidNotReceiveWithAnyArgs().Save(default!);
        fake.Work.DidNotReceive().Commit();
    }

    [Fact]
    public void SV06_SaveToday_DoneBeforeDueTime_EarnsBonusAndCommitsAllTables()
    {
        var fake = new FakeWork();
        var tonight = Occurrence(At(2026, 11, 30, 21), id: 7);
        fake.Occurrences.FindByIds(1, Arg.Any<IReadOnlyCollection<int>>()).Returns([Record(tonight)]);
        fake.Plans.FindById(1).Returns(Make.Plan(PlanStatus.Active, PlanHabit()));
        var service = new JournalService(fake.Factory, new FakeClock(Now));

        service.SaveToday(Anna, "Đọc trưa", [new JournalEntryInput(7, 20)]);

        Assert.Equal((OccurrenceStatus.Done, 1), (tonight.Status, tonight.BonusPoints));
        fake.Occurrences.Received(1).Update(tonight);
        fake.Journals.Received(1).Save(Arg.Is<DailyJournal>(j => j.JournalDate == Day(2026, 11, 30) && j.Entries.Count == 1));
        fake.Work.Received(1).Commit();
    }

    [Fact]
    public void SV07_Admin_CannotReadPersonalData()
    {
        var fake = new FakeWork();

        Assert.Throws<AuthorizationException>(() => new CategoryService(fake.Factory).List(Admin));
        Assert.Throws<AuthorizationException>(() => new JournalService(fake.Factory, new FakeClock(Now)).GetToday(Admin));
        fake.Factory.DidNotReceive().Begin();
    }

    [Fact]
    public void SV08_Report_ClosesExpiredPendingBeforeCounting()
    {
        var fake = new FakeWork();
        var expired = Occurrence(At(2026, 11, 26, 21), id: 1);
        fake.Occurrences.Search(1, Arg.Is<OccurrenceFilter>(f => f.Status == OccurrenceStatus.Pending)).Returns([Record(expired)]);
        var service = new ReportService(fake.Factory, new FakeClock(Now));

        service.Search(Anna, new OccurrenceFilter());

        Assert.Equal(OccurrenceStatus.Missed, expired.Status);
        fake.Occurrences.Received(1).Update(expired);
    }

    [Fact]
    public void SV09_CreateCategory_DuplicateVietnameseNameIgnoringCase_IsRejected()
    {
        var fake = new FakeWork();
        fake.Categories.ListByUser(1).Returns([new CategorySummary(Category(), 0)]);   // "Sức khỏe"

        var error = Assert.Throws<ValidationException>(() => new CategoryService(fake.Factory).Create(Anna, "SỨC KHỎE"));

        Assert.Equal("Name", error.Field);
        fake.Categories.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public void SV10_DeleteCategory_WithHabits_IsRejectedByBR09()
    {
        var fake = new FakeWork();
        fake.Categories.FindById(1).Returns(Category());
        fake.Categories.ListByUser(1).Returns([new CategorySummary(Category(), 2)]);

        var error = Assert.Throws<BusinessRuleException>(() => new CategoryService(fake.Factory).Delete(Anna, 1));

        Assert.Equal("BR09", error.Rule);
        fake.Categories.DidNotReceiveWithAnyArgs().Delete(default);
    }

    [Fact]
    public void SV11_Preview_ReportsConflictAsWarningWithoutSaving()
    {
        var fake = new FakeWork();
        fake.Habits.FindById(1).Returns(Habit.Restore(1, 1, 1, "Đọc sách", "trang", 20, false, Now));
        fake.Occurrences.Search(1, Arg.Any<OccurrenceFilter>())
            .Returns([Record(Occurrence(At(2026, 12, 1, 21, 15), id: 50), "Học tiếng Anh", planId: 2)]);
        var service = new PlanService(fake.Factory, new FakeClock(Now), RecurrenceRuleFactory.CreateDefault());
        var input = new PlanInput(null, "Tháng 12", Day(2026, 12, 1), Day(2026, 12, 3), null,
            [new PlanHabitInput(1, 20, new RecurrenceSpec(IntervalRecurrence.KindKey, 1, IntervalUnit.Day), new TimeOnly(21, 0), 45, 10)]);

        var preview = service.Preview(Anna, input);

        Assert.Equal(3, preview.OccurrenceCount);
        Assert.Contains("Học tiếng Anh", preview.ConflictMessage);
        fake.Work.DidNotReceive().Commit();
    }
}
