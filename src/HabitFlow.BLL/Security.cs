using System.Security.Cryptography;
using HabitFlow.Domain;

namespace HabitFlow.BLL;

/// <summary>
/// Phiên đăng nhập. Constructor internal: chỉ AuthService tạo được, GUI không tự dựng phiên với UserId tùy ý.
/// </summary>
public sealed record UserSession
{
    internal UserSession(int userId, string username, string fullName, UserRole role)
    {
        UserId = userId;
        Username = username;
        FullName = fullName;
        Role = role;
    }

    public int UserId { get; }
    public string Username { get; }
    public string FullName { get; init; }
    public UserRole Role { get; }
    public bool IsAdmin => Role == UserRole.Admin;

    internal static UserSession Of(User user) => new(user.Id, user.Username, user.FullName, user.Role);
}

/// <summary>BR10: kiểm quyền tại tầng Service, không dựa vào việc ẩn nút trên Form.</summary>
internal static class Access
{
    public static void RequireMember(UserSession session)
    {
        if (session.Role != UserRole.Member)
            throw new AuthorizationException("Chức năng này chỉ dành cho tài khoản người dùng; quản trị viên không xem dữ liệu cá nhân.");
    }

    public static void RequireAdmin(UserSession session)
    {
        if (!session.IsAdmin)
            throw new AuthorizationException("Chức năng này chỉ dành cho quản trị viên.");
    }

    public static T Owned<T>(T? entity, Func<T, int> ownerOf, UserSession session, string what) where T : class =>
        entity is not null && ownerOf(entity) == session.UserId
            ? entity
            : throw new AuthorizationException($"Không tìm thấy {what} hoặc bạn không có quyền truy cập.");
}

/// <summary>PBKDF2-SHA256, salt ngẫu nhiên 16 byte, so sánh thời gian hằng số.</summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public (string Hash, string Salt) Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        return (Convert.ToBase64String(Derive(password, salt)), Convert.ToBase64String(salt));
    }

    public bool Verify(string password, string hash, string salt) =>
        CryptographicOperations.FixedTimeEquals(Derive(password, Convert.FromBase64String(salt)), Convert.FromBase64String(hash));

    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
}
