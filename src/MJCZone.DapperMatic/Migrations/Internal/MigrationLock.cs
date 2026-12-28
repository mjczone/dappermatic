using System.Security.Cryptography;
using System.Text;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// Names the lock that makes instances migrating one database take turns. Each provider takes it in its own way, in its
/// <see cref="Providers.Base.DatabaseMigrationScope"/>.
/// </summary>
internal static class MigrationLock
{
    /// <summary>
    /// Derives the provider-facing lock name from a seed. A hash keeps it within MySQL's 64 characters whatever
    /// the database and ledger are called.
    /// </summary>
    /// <param name="seed">The text the name is derived from.</param>
    /// <returns>The lock name.</returns>
    public static string GetName(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("dm-migrations\n" + seed.ToLowerInvariant()));
        return "dm_migrations_" + Convert.ToHexStringLower(hash)[..48];
    }
}
