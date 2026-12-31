using System.Data;
using MJCZone.DapperMatic.Providers;
using MJCZone.DapperMatic.Providers.Sqlite;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    /// <summary>
    /// Gets the methods that only SQLite has, such as those for its triggers.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The methods.</returns>
    /// <exception cref="NotSupportedException">The connection is to another database.</exception>
    public static SqliteConnectionMethods Sqlite(this IDbConnection db)
    {
        var methods = Database(db);
        return methods is ISqliteMethods sqlite
            ? new SqliteConnectionMethods(db, sqlite)
            : throw new NotSupportedException(
                $"The connection is to {methods.ProviderType}. Check db.GetDbProviderType() before you call db.Sqlite()."
            );
    }
}
