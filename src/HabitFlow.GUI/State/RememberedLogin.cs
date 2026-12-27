using System.Security.Cryptography;
using System.Text;
using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.GUI.State;

/// <summary>Windows bảo vệ mã phiên cho người dùng hiện tại. Mỗi tệp CSDL có một vị trí lưu riêng.</summary>
public sealed class RememberedLogin
{
    private readonly AuthService _auth;
    private readonly string _path;
    private readonly byte[] _databaseKey;
    private byte[]? _current;

    public RememberedLogin(AuthService auth, string databasePath, string? storageFolder = null)
    {
        _auth = auth;
        _databaseKey = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(databasePath).ToUpperInvariant()));
        storageFolder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HabitFlow", "Sessions");
        _path = Path.Combine(storageFolder, Convert.ToHexString(_databaseKey) + ".bin");
    }

    public UserSession? Restore()
    {
        try
        {
            var token = ProtectedData.Unprotect(File.ReadAllBytes(_path), _databaseKey, DataProtectionScope.CurrentUser);
            var session = _auth.RestoreLogin(token);
            if (session != null) _current = token;
            return session;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    public UserSession Login(string username, string password, bool remember)
    {
        var session = _auth.Login(username, password, remember, out var token);
        var temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (token == null)
            {
                if (File.Exists(_path)) File.Delete(_path);
            }
            else
            {
                var encrypted = ProtectedData.Protect(token, _databaseKey, DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllBytes(temp, encrypted);
                File.Move(temp, _path, overwrite: true);
            }
            _current = token;
            return session;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            if (token != null) _auth.ForgetLogin(token);
            throw new DataAccessException("Không cập nhật được tùy chọn ghi nhớ đăng nhập trên máy này.", ex);
        }
        finally { TryDelete(temp); }
    }

    public void Forget()
    {
        if (_current == null) return;
        _auth.ForgetLogin(_current);
        // Một phiên khác có thể vừa đăng nhập trên máy này. Chỉ xóa tệp của phiên đang đăng xuất.
        try
        {
            var stored = ProtectedData.Unprotect(File.ReadAllBytes(_path), _databaseKey, DataProtectionScope.CurrentUser);
            if (CryptographicOperations.FixedTimeEquals(stored, _current)) TryDelete(_path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            // Token đã bị thu hồi trong CSDL ở trên nên tệp còn sót lại cũng không đăng nhập được.
            System.Diagnostics.Trace.TraceWarning("Không xóa được tệp ghi nhớ đăng nhập: " + ex.Message);
        }
        _current = null;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("Không xóa được tệp ghi nhớ đăng nhập: " + ex.Message);
        }
    }
}
