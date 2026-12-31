using System.Security.Cryptography;
using System.Text;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// Hashes passwords the way PostgreSQL stores them (SCRAM-SHA-256), so that a password is never in a statement that the
/// server can log.
/// </summary>
internal static class PostgreSqlPassword
{
    private const int Iterations = 4096;

    /// <summary>
    /// Hashes a password with a new salt.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns>What PostgreSQL stores for it.</returns>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var salted = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC)),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            32
        );
        var storedKey = SHA256.HashData(HMACSHA256.HashData(salted, "Client Key"u8.ToArray()));
        var serverKey = HMACSHA256.HashData(salted, "Server Key"u8.ToArray());
        return $"SCRAM-SHA-256${Iterations}:{Convert.ToBase64String(salt)}"
            + $"${Convert.ToBase64String(storedKey)}:{Convert.ToBase64String(serverKey)}";
    }
}
