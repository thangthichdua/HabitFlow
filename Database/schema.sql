-- HabitFlow - Lược đồ CSDL (SQLite), 9 bảng 3NF.
-- Thời gian lưu dạng TEXT ISO-8601 'yyyy-MM-dd HH:mm:ss' (ngày: 'yyyy-MM-dd') để so sánh chuỗi đúng thứ tự.
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Users (
    UserId           INTEGER PRIMARY KEY AUTOINCREMENT,
    Username         TEXT    NOT NULL COLLATE NOCASE UNIQUE
                             CHECK (length(trim(Username)) BETWEEN 3 AND 50),
    PasswordHash     TEXT    NOT NULL,
    PasswordSalt     TEXT    NOT NULL,
    RememberTokenHash TEXT,
    FullName         TEXT    NOT NULL CHECK (length(trim(FullName)) BETWEEN 1 AND 100),
    Role             TEXT    NOT NULL CHECK (Role IN ('Admin', 'Member')),
    IsLocked         INTEGER NOT NULL DEFAULT 0 CHECK (IsLocked IN (0, 1)),
    FailedLoginCount INTEGER NOT NULL DEFAULT 0 CHECK (FailedLoginCount >= 0),
    CreatedAt        TEXT    NOT NULL
);

CREATE TABLE IF NOT EXISTS HabitCategories (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId     INTEGER NOT NULL REFERENCES Users (UserId),
    Name       TEXT    NOT NULL COLLATE NOCASE CHECK (length(trim(Name)) BETWEEN 1 AND 50),
    SortOrder  INTEGER NOT NULL DEFAULT 0,
    Color      TEXT    NOT NULL DEFAULT '#B4561E'
                       CHECK (length(Color) = 7 AND substr(Color, 1, 1) = '#'),  -- màu khối trên lịch biểu
    UNIQUE (UserId, Name),
    UNIQUE (CategoryId, UserId)          -- đích của khóa ngoại kép từ Habits (BR09)
);

CREATE TABLE IF NOT EXISTS Habits (
    HabitId       INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId        INTEGER NOT NULL REFERENCES Users (UserId),
    CategoryId    INTEGER NOT NULL,
    Name          TEXT    NOT NULL COLLATE NOCASE CHECK (length(trim(Name)) BETWEEN 1 AND 100),
    Unit          TEXT    NOT NULL CHECK (length(trim(Unit)) BETWEEN 1 AND 20),
    DefaultTarget REAL    NOT NULL CHECK (DefaultTarget > 0),
    IsArchived    INTEGER NOT NULL DEFAULT 0 CHECK (IsArchived IN (0, 1)),
    Icon          TEXT    NOT NULL DEFAULT 'star' CHECK (length(Icon) BETWEEN 1 AND 30),
    Description   TEXT    CHECK (Description IS NULL OR length(Description) <= 200),
    CreatedAt     TEXT    NOT NULL,
    UNIQUE (UserId, Name),
    -- BR09: thói quen chỉ thuộc danh mục của chính chủ; không xóa được danh mục còn thói quen.
    FOREIGN KEY (CategoryId, UserId) REFERENCES HabitCategories (CategoryId, UserId) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS Plans (
    PlanId    INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId    INTEGER NOT NULL REFERENCES Users (UserId),
    Name      TEXT    NOT NULL CHECK (length(trim(Name)) BETWEEN 1 AND 100),
    StartDate TEXT    NOT NULL,
    EndDate   TEXT    NOT NULL,
    Status    TEXT    NOT NULL DEFAULT 'Draft'
                      CHECK (Status IN ('Draft', 'Active', 'Completed', 'Cancelled')),
    Note      TEXT,
    Priority  TEXT    NOT NULL DEFAULT 'Medium' CHECK (Priority IN ('Low', 'Medium', 'High')),
    CreatedAt TEXT    NOT NULL,
    UpdatedAt TEXT    NOT NULL,
    CHECK (EndDate >= StartDate)
);

-- Liên kết n-n Plans <-> Habits có thuộc tính (mục tiêu + cấu hình lịch lặp).
-- RecurrenceKind không bị khóa bằng danh sách IN: thêm một kiểu lặp mới (lớp RecurrenceRule mới, OCP)
-- không phải sửa lược đồ; tính hợp lệ của tham số do Domain kiểm.
CREATE TABLE IF NOT EXISTS PlanHabits (
    PlanHabitId           INTEGER PRIMARY KEY AUTOINCREMENT,
    PlanId                INTEGER NOT NULL REFERENCES Plans (PlanId) ON DELETE CASCADE,
    HabitId               INTEGER NOT NULL REFERENCES Habits (HabitId),
    TargetValue           REAL    NOT NULL CHECK (TargetValue > 0),
    RecurrenceKind        TEXT    NOT NULL CHECK (length(RecurrenceKind) BETWEEN 1 AND 30),
    IntervalValue         REAL,
    IntervalUnit          TEXT    CHECK (IntervalUnit IN ('Hour', 'Day', 'Week', 'Month', 'Year')),
    MonthDay              INTEGER CHECK (MonthDay BETWEEN 1 AND 31),
    ScheduleStartDate     TEXT,                                  -- NULL: bắt đầu cùng mục tiêu
    StartTime             TEXT    NOT NULL,                       -- 'HH:mm'
    DurationMinutes       INTEGER NOT NULL CHECK (DurationMinutes BETWEEN 1 AND 1440),
    ReminderMinutesBefore INTEGER CHECK (ReminderMinutesBefore BETWEEN 0 AND 1440),
    UNIQUE (PlanId, HabitId),
    CHECK (IntervalValue IS NULL OR IntervalValue > 0),
    CHECK ((IntervalValue IS NULL) = (IntervalUnit IS NULL))
);

CREATE TABLE IF NOT EXISTS PlanHabitWeekdays (
    PlanHabitId INTEGER NOT NULL REFERENCES PlanHabits (PlanHabitId) ON DELETE CASCADE,
    DayOfWeek   INTEGER NOT NULL CHECK (DayOfWeek BETWEEN 0 AND 6),   -- 0 = Chủ nhật (System.DayOfWeek)
    PRIMARY KEY (PlanHabitId, DayOfWeek)
);

-- Mỗi lượt thực hiện theo lịch; TargetSnapshot giữ mục tiêu tại thời điểm sinh lượt (BR07).
CREATE TABLE IF NOT EXISTS HabitOccurrences (
    OccurrenceId   INTEGER PRIMARY KEY AUTOINCREMENT,
    PlanHabitId    INTEGER NOT NULL REFERENCES PlanHabits (PlanHabitId) ON DELETE CASCADE,
    DueAt          TEXT    NOT NULL,
    TargetSnapshot REAL    NOT NULL CHECK (TargetSnapshot > 0),
    Status         TEXT    NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Done', 'Missed')),
    CompletedAt    TEXT,
    BonusPoints    INTEGER NOT NULL DEFAULT 0 CHECK (BonusPoints >= 0),
    ReminderSentAt TEXT,
    UNIQUE (PlanHabitId, DueAt),
    CHECK (Status <> 'Done' OR CompletedAt IS NOT NULL),
    CHECK (BonusPoints = 0 OR Status = 'Done')
);

CREATE TABLE IF NOT EXISTS DailyJournals (
    JournalId   INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId      INTEGER NOT NULL REFERENCES Users (UserId),
    JournalDate TEXT    NOT NULL,
    Note        TEXT,
    CreatedAt   TEXT    NOT NULL,
    UNIQUE (UserId, JournalDate)
);

-- Liên kết n-n DailyJournals <-> HabitOccurrences có thuộc tính: một lượt có thể được ghi ở nhật ký
-- ngày của nó rồi ghi bù/sửa ở nhật ký ngày sau; bản ghi có RecordedAt mới nhất là kết quả hiệu lực.
CREATE TABLE IF NOT EXISTS JournalEntries (
    JournalId    INTEGER NOT NULL REFERENCES DailyJournals (JournalId) ON DELETE CASCADE,
    OccurrenceId INTEGER NOT NULL REFERENCES HabitOccurrences (OccurrenceId) ON DELETE RESTRICT,
    ActualValue  REAL    NOT NULL CHECK (ActualValue >= 0),
    RecordedAt   TEXT    NOT NULL,
    Note         TEXT,
    PRIMARY KEY (JournalId, OccurrenceId)
);

CREATE INDEX IF NOT EXISTS IX_HabitOccurrences_DueAt     ON HabitOccurrences (DueAt);
CREATE INDEX IF NOT EXISTS IX_JournalEntries_Occurrence  ON JournalEntries (OccurrenceId);
CREATE INDEX IF NOT EXISTS IX_PlanHabits_Habit           ON PlanHabits (HabitId);
CREATE INDEX IF NOT EXISTS IX_Habits_Category            ON Habits (CategoryId, UserId);
CREATE INDEX IF NOT EXISTS IX_Plans_User_Status          ON Plans (UserId, Status);

-- Phiên bản lược đồ; SqliteDatabase.Migrate nâng cấp tệp CSDL cũ hơn.
PRAGMA user_version = 4;
