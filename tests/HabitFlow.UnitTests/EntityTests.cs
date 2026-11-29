using HabitFlow.Domain;
using static HabitFlow.UnitTests.Make;

namespace HabitFlow.UnitTests;

/// <summary>Bất biến của User, HabitCategory, Habit (BR09), DailyJournal (BR04) và chuẩn hóa tên.</summary>
public class EntityTests
{
    [Theory]
    [InlineData("Sức Khỏe", "sức khỏe", true)]
    [InlineData("ỨNG DỤNG", "ứng dụng", true)]
    [InlineData("Học", "Học", true)]          // "ọ" dựng sẵn vs "o" + dấu nặng tổ hợp
    [InlineData("  Đọc   sách ", "Đọc sách", true)]
    [InlineData("Học", "Hoc", false)]
    public void TC45_SameName_IgnoresCaseSpacesAndUnicodeForm(string a, string b, bool expected)
    {
        Assert.Equal(expected, Text.SameName(a, b));
    }

    [Fact]
    public void TC46_FifthFailedLogin_LocksAccount_UnlockResets()
    {
        var user = new User("anna", "Anna", UserRole.Member, "h", "s", At(2026, 11, 30));
        for (var i = 0; i < 4; i++)
            user.RegisterFailedLogin();
        var lockedAfterFour = user.IsLocked;

        user.RegisterFailedLogin();

        Assert.False(lockedAfterFour);
        Assert.Throws<AuthorizationException>(user.EnsureCanLogin);
        user.Unlock();
        Assert.Equal((false, 0), (user.IsLocked, user.FailedLoginCount));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("anh tu")]
    [InlineData("nguyễn")]
    [InlineData("a;DROP TABLE Users")]
    public void TC47_Username_RejectsShortSpacedAccentedOrSymbolNames(string username)
    {
        var error = Assert.Throws<ValidationException>(() => new User(username, "X", UserRole.Member, "h", "s", At(2026, 11, 30)));

        Assert.Equal("Username", error.Field);
    }

    [Fact]
    public void TC48_Habit_CannotUseOtherUsersOrUnsavedCategory()
    {
        var habit = new Habit(Category(id: 1, userId: 1), "Chạy bộ", "phút", 30m, At(2026, 11, 30));

        var foreign = Assert.Throws<BusinessRuleException>(() => habit.MoveTo(Category(id: 2, userId: 2)));
        var unsaved = Assert.Throws<BusinessRuleException>(() =>
            new Habit(new HabitCategory(1, "Mới", 2), "Đọc sách", "trang", 20m, At(2026, 11, 30)));

        Assert.Equal(("BR09", "BR09"), (foreign.Rule, unsaved.Rule));
        Assert.Equal(1, habit.CategoryId);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void TC49_CategoryColor_MustBeHexRgb(string color)
    {
        Assert.Throws<ValidationException>(() => new HabitCategory(1, "Sức khỏe", 1, color));
        Assert.Equal("#AABBCC", new HabitCategory(1, "Sức khỏe", 1, "#aabbcc").Color);
    }

    [Fact]
    public void TC50_Journal_OnlyTodayWritable_RecordTwiceKeepsOneEntry()
    {
        var now = At(2026, 11, 30, 22);
        var today = new DailyJournal(1, Day(2026, 11, 30));
        var yesterday = new DailyJournal(1, Day(2026, 11, 29));
        var occurrence = Occurrence(At(2026, 11, 30, 21), id: 5);

        today.Record(occurrence, 10m, now);
        today.Record(occurrence, 20m, now.AddMinutes(5));
        var error = Assert.Throws<BusinessRuleException>(() => yesterday.Record(occurrence, 20m, now));

        Assert.Equal("BR04", error.Rule);
        Assert.Single(today.Entries);
        Assert.Equal(20m, today.Entries[0].ActualValue);
        Assert.Equal(OccurrenceStatus.Done, occurrence.Status);
    }

    [Fact]
    public void TC50b_Journal_CatchUpEntryForEarlierOccurrence_GoesIntoTodaysJournal()
    {
        var today = new DailyJournal(1, Day(2026, 11, 30));
        var fromSaturday = Occurrence(At(2026, 11, 28, 21), id: 9);

        today.Record(fromSaturday, 20m, At(2026, 11, 30, 8));

        Assert.Equal(9, today.Entries[0].OccurrenceId);
        Assert.Equal(OccurrenceStatus.Done, fromSaturday.Status);
    }
}
