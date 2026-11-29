namespace HabitFlow.Domain;

/// <summary>Gốc của cây ngoại lệ nghiệp vụ; GUI chỉ hiển thị Message (tiếng Việt), không lộ stack trace.</summary>
public abstract class HabitFlowException : Exception
{
    protected HabitFlowException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Dữ liệu nhập sai; Field là tên thuộc tính để GUI đánh dấu đúng ô lỗi.</summary>
public class ValidationException : HabitFlowException
{
    public string Field { get; }

    public ValidationException(string field, string message) : base(message) => Field = field;
}

/// <summary>Vi phạm một quy tắc nghiệp vụ BRxx.</summary>
public class BusinessRuleException : HabitFlowException
{
    public string Rule { get; }

    public BusinessRuleException(string rule, string message) : base(message) => Rule = rule;
}

public sealed class ScheduleConflictException : BusinessRuleException
{
    public ScheduleConflict Conflict { get; }

    public ScheduleConflictException(ScheduleConflict conflict) : base("BR02", conflict.Describe()) => Conflict = conflict;
}

public sealed class InvalidStateTransitionException : BusinessRuleException
{
    public PlanStatus From { get; }
    public PlanStatus To { get; }

    public InvalidStateTransitionException(PlanStatus from, PlanStatus to)
        : base("BR08", $"Không thể chuyển kế hoạch từ \"{from.ToVietnamese()}\" sang \"{to.ToVietnamese()}\".")
    {
        From = from;
        To = to;
    }
}

public sealed class AuthorizationException : HabitFlowException
{
    public AuthorizationException(string message) : base(message) { }
}

public sealed class DataAccessException : HabitFlowException
{
    public DataAccessException(string message, Exception inner) : base(message, inner) { }
}
