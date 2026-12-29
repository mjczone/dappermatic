using System.Data;
using MJCZone.DapperMatic.Providers;
using MJCZone.DapperMatic.Providers.PostgreSql;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    /// <summary>
    /// Gets the methods that only PostgreSQL has, such as those for policies.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The methods.</returns>
    /// <exception cref="NotSupportedException">The connection is to another database.</exception>
    public static PostgreSqlConnectionMethods PostgreSql(this IDbConnection db)
    {
        var methods = Database(db);
        return methods is IPostgreSqlMethods postgreSql
            ? new PostgreSqlConnectionMethods(db, postgreSql)
            : throw new NotSupportedException(
                $"The connection is to {methods.ProviderType}. Check db.GetDbProviderType() before you call db.PostgreSql()."
            );
    }
}
