using System.Text.RegularExpressions;

namespace HabitFlow.Domain;

public sealed partial class User
{
    public const int MaxFailedLogins = 5;

    public int Id { get; internal set; }
    public string Username { get; }
    public string FullName { get; private set; }
    public UserRole Role { get; }
    public string PasswordHash { get; private set; }
    public string PasswordSalt { get; private set; }
    public bool IsLocked { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime CreatedAt { get; }

    public User(string username, string fullName, UserRole role, string passwordHash, string passwordSalt, DateTime now)
    {
        var name = Text.Normalize(username);
        if (!UsernamePattern().IsMatch(name))
            throw new ValidationException(nameof(Username),
                "Tên đăng nhập gồm 3–50 ký tự: chữ không dấu, chữ số, dấu chấm hoặc gạch dưới.");
        Username = name;
        FullName = Text.Required(fullName, nameof(FullName), "Họ tên", 100);
        Role = role;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        CreatedAt = now;
    }

    public bool IsAdmin => Role == UserRole.Admin;

    public void EnsureCanLogin()
    {
        if (IsLocked)
            throw new AuthorizationException("Tài khoản đã bị khóa. Hãy liên hệ quản trị viên để mở khóa.");
    }

    /// <summary>Sai mật khẩu liên tiếp MaxFailedLogins lần thì tự khóa.</summary>
    public void RegisterFailedLogin()
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
            IsLocked = true;
    }

    public void RegisterSuccessfulLogin() => FailedLoginCount = 0;

    public void Lock() => IsLocked = true;

    public void Unlock()
    {
        IsLocked = false;
        FailedLoginCount = 0;
    }

    public void Rename(string fullName) => FullName = Text.Required(fullName, nameof(FullName), "Họ tên", 100);

    public void ChangePassword(string passwordHash, string passwordSalt)
    {
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
    }

    internal static User Restore(int id, string username, string fullName, UserRole role, string hash, string salt,
        bool isLocked, int failedLoginCount, DateTime createdAt) =>
        new(username, fullName, role, hash, salt, createdAt) { Id = id, IsLocked = isLocked, FailedLoginCount = failedLoginCount };

    [GeneratedRegex("^[A-Za-z0-9._]{3,50}$")]
    private static partial Regex UsernamePattern();
}
