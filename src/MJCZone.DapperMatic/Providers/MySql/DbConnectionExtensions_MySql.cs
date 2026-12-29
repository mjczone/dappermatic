using System.Data;
using MJCZone.DapperMatic.Providers;
using MJCZone.DapperMatic.Providers.MySql;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    /// <summary>
    /// Gets the methods that only MySQL and MariaDB have, such as those for filtered views.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The methods.</returns>
    /// <exception cref="NotSupportedException">The connection is to another database.</exception>
    public static MySqlConnectionMethods MySql(this IDbConnection db)
    {
        var methods = Database(db);
        return methods is IMySqlMethods mySql
            ? new MySqlConnectionMethods(db, mySql)
            : throw new NotSupportedException(
                $"The connection is to {methods.ProviderType}. Check db.GetDbProviderType() before you call db.MySql()."
            );
    }
}
