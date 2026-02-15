using System.Security.Cryptography;

namespace CodeReleasePlatform.Web.Security;

/// <summary>
/// 密码哈希工具，提供 PBKDF2 哈希与校验能力。
/// </summary>
public static class PasswordHashing
{
    private const string Algorithm = "PBKDF2";
    private const string DefaultPrf = "SHA256";
    private const int Iterations = 100000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    /// <summary>
    /// 生成密码哈希字符串（格式：PBKDF2$PRF$迭代$Salt$Hash）。
    /// </summary>
    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Algorithm}${DefaultPrf}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// 校验明文密码与已存储哈希是否匹配。
    /// </summary>
    public static bool VerifyPassword(string password, string stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return false;
        }

        var parts = stored.Split('$');
        if (parts.Length != 5 || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[2], out var iterations) || iterations <= 0)
        {
            return false;
        }
        
        var hashAlgorithm = ParsePrf(parts[1]);
        if (hashAlgorithm == null)
        {
            return false;
        }

        byte[] salt;
        byte[] expectedHash;

        try
        {
            salt = Convert.FromBase64String(parts[3]);
            expectedHash = Convert.FromBase64String(parts[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, hashAlgorithm.Value, expectedHash.Length);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    /// <summary>
    /// 将 PRF 字符串解析为 HashAlgorithmName。
    /// </summary>
    private static HashAlgorithmName? ParsePrf(string prf)
    {
        if (string.Equals(prf, "SHA256", StringComparison.OrdinalIgnoreCase))
        {
            return HashAlgorithmName.SHA256;
        }

        if (string.Equals(prf, "SHA1", StringComparison.OrdinalIgnoreCase))
        {
            return HashAlgorithmName.SHA1;
        }

        return null;
    }
}
