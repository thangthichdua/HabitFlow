using HabitFlow.Domain;

namespace HabitFlow.BLL;

/// <summary>F2.1: danh mục do người dùng tự tạo, tự sắp xếp (BR09).</summary>
public sealed class CategoryService(IUnitOfWorkFactory unitOfWork)
{
    public IReadOnlyList<CategorySummary> List(UserSession session)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        return work.Categories.ListByUser(session.UserId);
    }

    public HabitCategory Create(UserSession session, string name, string? color = null)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var existing = work.Categories.ListByUser(session.UserId);
        EnsureUniqueName(existing, name, exceptId: null);
        var category = new HabitCategory(session.UserId, name,
            existing.Count == 0 ? 1 : existing.Max(c => c.Category.SortOrder) + 1, color);
        work.Categories.Add(category);
        work.Commit();
        return category;
    }

    public void Update(UserSession session, int categoryId, string name, string color)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var category = Load(work, session, categoryId);
        EnsureUniqueName(work.Categories.ListByUser(session.UserId), name, categoryId);
        category.Rename(name);
        category.ChangeColor(color);
        work.Categories.Update(category);
        work.Commit();
    }

    public void Delete(UserSession session, int categoryId)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        Load(work, session, categoryId);
        var summary = work.Categories.ListByUser(session.UserId).Single(c => c.Category.Id == categoryId);
        if (summary.HabitCount > 0)
            throw new BusinessRuleException("BR09",
                $"Danh mục còn {summary.HabitCount} thói quen; hãy chuyển hoặc lưu trữ chúng trước khi xóa.");
        work.Categories.Delete(categoryId);
        work.Commit();
    }

    /// <summary>Đổi chỗ với danh mục liền trên (direction = -1) hoặc liền dưới (+1).</summary>
    public void Move(UserSession session, int categoryId, int direction)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var ordered = work.Categories.ListByUser(session.UserId).Select(c => c.Category).OrderBy(c => c.SortOrder).ToList();
        var index = ordered.FindIndex(c => c.Id == categoryId);
        if (index < 0)
            throw new AuthorizationException("Không tìm thấy danh mục hoặc bạn không có quyền truy cập.");
        var neighbor = index + Math.Sign(direction);
        if (neighbor < 0 || neighbor >= ordered.Count)
            return;
        var (a, b) = (ordered[index], ordered[neighbor]);
        var order = a.SortOrder;
        a.MoveTo(b.SortOrder);
        b.MoveTo(order);
        work.Categories.Update(a);
        work.Categories.Update(b);
        work.Commit();
    }

    internal static HabitCategory Load(IUnitOfWork work, UserSession session, int categoryId) =>
        Access.Owned(work.Categories.FindById(categoryId), c => c.UserId, session, "danh mục");

    private static void EnsureUniqueName(IEnumerable<CategorySummary> categories, string name, int? exceptId)
    {
        if (categories.Any(c => c.Category.Id != exceptId && Text.SameName(c.Category.Name, name)))
            throw new ValidationException(nameof(HabitCategory.Name), "Đã có danh mục cùng tên.");
    }
}

/// <summary>F2.2: thói quen; phải chọn danh mục đã có (BR09).</summary>
public sealed class HabitService(IUnitOfWorkFactory unitOfWork, IClock clock)
{
    public IReadOnlyList<Habit> List(UserSession session)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        return work.Habits.ListByUser(session.UserId);
    }

    public Habit Create(UserSession session, int categoryId, string name, string unit, decimal defaultTarget,
        string? icon = null, string? description = null)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var category = CategoryService.Load(work, session, categoryId);
        EnsureUniqueName(work, session, name, exceptId: null);
        var habit = new Habit(category, name, unit, defaultTarget, clock.Now, icon, description);
        work.Habits.Add(habit);
        work.Commit();
        return habit;
    }

    /// <summary>icon = null: giữ nguyên biểu tượng và mô tả.</summary>
    public void Update(UserSession session, int habitId, int categoryId, string name, string unit, decimal defaultTarget,
        string? icon = null, string? description = null)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var habit = Load(work, session, habitId);
        EnsureUniqueName(work, session, name, habitId);
        habit.Update(name, unit, defaultTarget);
        if (icon != null)
            habit.Describe(icon, description);
        habit.MoveTo(CategoryService.Load(work, session, categoryId));
        work.Habits.Update(habit);
        work.Commit();
    }

    public void SetArchived(UserSession session, int habitId, bool archived)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var habit = Load(work, session, habitId);
        if (archived) habit.Archive();
        else habit.Unarchive();
        work.Habits.Update(habit);
        work.Commit();
    }

    /// <summary>Chỉ xóa được thói quen chưa từng đưa vào kế hoạch; đã có lịch/lịch sử thì phải lưu trữ (giữ BR07).</summary>
    public void Delete(UserSession session, int habitId)
    {
        Access.RequireMember(session);
        using var work = unitOfWork.Begin();
        var habit = Load(work, session, habitId);
        if (work.Habits.IsUsed(habit.Id))
            throw new BusinessRuleException("BR07", "Thói quen đã có lịch hoặc lịch sử trong mục tiêu, không thể xóa. Hãy lưu trữ để ẩn nó.");
        work.Habits.Delete(habit.Id);
        work.Commit();
    }

    internal static Habit Load(IUnitOfWork work, UserSession session, int habitId) =>
        Access.Owned(work.Habits.FindById(habitId), h => h.UserId, session, "thói quen");

    private static void EnsureUniqueName(IUnitOfWork work, UserSession session, string name, int? exceptId)
    {
        if (work.Habits.ListByUser(session.UserId).Any(h => h.Id != exceptId && Text.SameName(h.Name, name)))
            throw new ValidationException(nameof(Habit.Name), "Đã có thói quen cùng tên.");
    }
}
