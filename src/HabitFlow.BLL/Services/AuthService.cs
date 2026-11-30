using System.Security.Cryptography;
using HabitFlow.Domain;

namespace HabitFlow.BLL;

/// <summary>F1.1, F1.3: đăng nhập, tự tạo tài khoản Member, hồ sơ, đổi mật khẩu.</summary>
public sealed class AuthService(IUnitOfWorkFactory unitOfWork, IPasswordHasher hasher, IClock clock)
{
    public const int MinPasswordLength = 6;
    private const string InvalidLogin = "Tên đăng nhập hoặc mật khẩu không đúng.";

    public UserSession Register(string username, string fullName, string password, string confirmPassword)
    {
        ValidateNewPassword(password, confirmPassword);
        using var work = unitOfWork.Begin();
        if (work.Users.FindByUsername(Text.Normalize(username)) is not null)
            throw new ValidationException(nameof(User.Username), "Tên đăng nhập đã tồn tại.");
        var (hash, salt) = hasher.Hash(password);
        var user = new User(username, fullName, UserRole.Member, hash, salt, clock.Now);
        work.Users.Add(user);
        work.Commit();
        return UserSession.Of(user);
    }

    public UserSession Login(string username, string password) => Login(username, password, false, out _);

    public UserSession Login(string username, string password, bool remember, out byte[]? token)
    {
        token = null;
        using var work = unitOfWork.Begin();
        var user = work.Users.FindByUsername(Text.Normalize(username)) ?? throw new AuthorizationException(InvalidLogin);
        user.EnsureCanLogin();
        if (!hasher.Verify(password ?? string.Empty, user.PasswordHash, user.PasswordSalt))
        {
            user.RegisterFailedLogin();
            work.Users.Update(user);
            work.Commit();
            throw new AuthorizationException(user.IsLocked
                ? $"Sai mật khẩu {User.MaxFailedLogins} lần liên tiếp, tài khoản đã bị khóa."
                : InvalidLogin);
        }
        user.RegisterSuccessfulLogin();
        work.Users.Update(user);
        if (remember)
        {
            token = RandomNumberGenerator.GetBytes(32);
            work.Users.SetRememberToken(user.Id, TokenHash(token));
        }
        work.Commit();
        return UserSession.Of(user);
    }

    public UserSession? RestoreLogin(byte[] token)
    {
        if (token.Length != 32) return null;
        using var work = unitOfWork.Begin();
        var user = work.Users.FindByRememberToken(TokenHash(token));
        return user == null ? null : UserSession.Of(user);
    }

    public void ForgetLogin(byte[] token)
    {
        using var work = unitOfWork.Begin();
        work.Users.RevokeRememberToken(TokenHash(token));
        work.Commit();
    }

    private static string TokenHash(byte[] token) => Convert.ToHexString(SHA256.HashData(token));

    public void ChangePassword(UserSession session, string currentPassword, string newPassword, string confirmPassword)
    {
        ValidateNewPassword(newPassword, confirmPassword);
        using var work = unitOfWork.Begin();
        var user = Access.Owned(work.Users.FindById(session.UserId), u => u.Id, session, "tài khoản");
        if (!hasher.Verify(currentPassword ?? string.Empty, user.PasswordHash, user.PasswordSalt))
            throw new ValidationException("CurrentPassword", "Mật khẩu hiện tại không đúng.");
        var (hash, salt) = hasher.Hash(newPassword);
        user.ChangePassword(hash, salt);
        work.Users.Update(user);
        work.Commit();
    }

    public UserSession UpdateProfile(UserSession session, string fullName)
    {
        using var work = unitOfWork.Begin();
        var user = Access.Owned(work.Users.FindById(session.UserId), u => u.Id, session, "tài khoản");
        user.Rename(fullName);
        work.Users.Update(user);
        work.Commit();
        return session with { FullName = user.FullName };
    }

    internal static void ValidateNewPassword(string password, string confirmPassword, string field = "NewPassword")
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new ValidationException(field, $"Mật khẩu phải có ít nhất {MinPasswordLength} ký tự.");
        if (password != confirmPassword)
            throw new ValidationException("ConfirmPassword", "Mật khẩu nhập lại không khớp.");
    }
}

/// <summary>F1.2: quản trị tài khoản (chỉ Admin).</summary>
public sealed class AccountService(IUnitOfWorkFactory unitOfWork, IPasswordHasher hasher, IClock clock)
{
    public IReadOnlyList<User> List(UserSession session)
    {
        Access.RequireAdmin(session);
        using var work = unitOfWork.Begin();
        return work.Users.List();
    }

    public User Create(UserSession session, string username, string fullName, UserRole role, string password)
    {
        Access.RequireAdmin(session);
        AuthService.ValidateNewPassword(password, password, "Password");
        using var work = unitOfWork.Begin();
        if (work.Users.FindByUsername(Text.Normalize(username)) is not null)
            throw new ValidationException(nameof(User.Username), "Tên đăng nhập đã tồn tại.");
        var (hash, salt) = hasher.Hash(password);
        var user = new User(username, fullName, role, hash, salt, clock.Now);
        work.Users.Add(user);
        work.Commit();
        return user;
    }

    public void SetLocked(UserSession session, int userId, bool locked)
    {
        Access.RequireAdmin(session);
        if (userId == session.UserId)
            throw new BusinessRuleException("BR10", "Không thể tự khóa tài khoản đang đăng nhập.");
        Change(userId, user =>
        {
            if (locked) user.Lock();
            else user.Unlock();
        });
    }

    public void ResetPassword(UserSession session, int userId, string newPassword)
    {
        Access.RequireAdmin(session);
        AuthService.ValidateNewPassword(newPassword, newPassword);
        var (hash, salt) = hasher.Hash(newPassword);
        Change(userId, user =>
        {
            user.ChangePassword(hash, salt);
            user.Unlock();
        });
    }

    private void Change(int userId, Action<User> change)
    {
        using var work = unitOfWork.Begin();
        var user = work.Users.FindById(userId) ?? throw new BusinessRuleException("BR10", "Không tìm thấy tài khoản.");
        change(user);
        work.Users.Update(user);
        work.Commit();
    }
}
