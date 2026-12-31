using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// Factory class for creating MySQL specific database methods.
/// </summary>
public class MySqlMethodsFactory : DatabaseMethodsFactoryBase
{
    /// <summary>
    /// Determines whether the specified database connection supports custom connection settings.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns><c>true</c> if the connection supports custom settings; otherwise, <c>false</c>.</returns>
    public virtual bool SupportsConnectionCustom(IDbConnection db) => false;

    /// <summary>
    /// Determines whether the specified database connection is supported.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns><c>true</c> if the connection is supported; otherwise, <c>false</c>.</returns>
    public override bool SupportsConnection(IDbConnection db) =>
        SupportsConnectionCustom(db)
        || (db.GetType().FullName ?? string.Empty).Contains("mysql", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override DmDatabaseErrorKind? ClassifyError(DbException error)
    {
        var type = error.GetType().FullName ?? string.Empty;
        if (!type.StartsWith("MySql", StringComparison.Ordinal))
        {
            return null;
        }

        // MySqlConnector's ErrorCode is an enum of the server's numbers; MySql.Data's Number is the number.
        var number = DbProviderUtils.GetErrorNumber(error, "ErrorCode") is { } code && code > 0 && code < 100_000 ? code : DbProviderUtils.GetErrorNumber(error, "Number");
        return number switch
        {
            1062 or 1586 => DmDatabaseErrorKind.UniqueViolation,
            1451 or 1452 or 1216 or 1217 => DmDatabaseErrorKind.ForeignKeyViolation,
            1048 or 1364 => DmDatabaseErrorKind.NotNullViolation,
            3819 or 4025 => DmDatabaseErrorKind.CheckViolation,
            1406 or 1264 or 1690 => DmDatabaseErrorKind.ValueOutOfRange,
            1366 or 1292 or 1265 or 1411 => DmDatabaseErrorKind.InvalidValue,
            1213 => DmDatabaseErrorKind.Deadlock,
            1205 or 3024 => DmDatabaseErrorKind.Timeout,
            1044 or 1045 or 1142 or 1143 or 1227 or 1370 => DmDatabaseErrorKind.PermissionDenied,
            1146 or 1054 or 1049 or 1305 => DmDatabaseErrorKind.ObjectNotFound,
            1040 or 1042 or 1043 or 2002 or 2003 or 2006 or 2013 => DmDatabaseErrorKind.ConnectionFailed,
            _ => DmDatabaseErrors.FromSqlState(error.SqlState),
        };
    }

    /// <summary>
    /// Creates the core database methods for MySQL.
    /// </summary>
    /// <returns>An instance of <see cref="IDatabaseMethods"/> for MySQL.</returns>
    protected override IDatabaseMethods CreateMethodsCore() => new MySqlMethods();
}
