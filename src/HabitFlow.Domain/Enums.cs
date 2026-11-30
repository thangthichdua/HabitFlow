namespace HabitFlow.Domain;

public enum UserRole { Admin, Member }

public enum PlanStatus { Draft, Active, Completed, Cancelled }

public enum PlanPriority { Low, Medium, High }

public enum OccurrenceStatus { Pending, Done, Missed }

public enum IntervalUnit { Hour, Day, Week, Month, Year }

/// <summary>Kết cục của một lượt tại một thời điểm xem, dùng cho streak và tỷ lệ.</summary>
public enum OccurrenceOutcome { Future, Open, Done, Missed }
