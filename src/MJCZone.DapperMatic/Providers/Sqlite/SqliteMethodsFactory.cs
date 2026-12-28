using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
///  Provides SQLite specific database methods.
/// </summary>
public class SqliteMethodsFactory : DatabaseMethodsFactoryBase
{
    /// <summary>
    ///  Initializes a new instance of the <see cref="SqliteMethodsFactory"/> class.
    /// </summary>
    /// <param name="db">Database connection.</param>
    /// <returns>true/false.</returns>
    public virtual bool SupportsConnectionCustom(IDbConnection db) => false;

    /// <inheritdoc/>
    public override bool SupportsConnection(IDbConnection db) =>
        SupportsConnectionCustom(db)
        || (db.GetType().FullName ?? string.Empty).Contains("sqlite", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override DmDatabaseErrorKind? ClassifyError(DbException error)
    {
        var type = error.GetType().FullName ?? string.Empty;
        if (!type.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Extended result codes where the driver gives them (Microsoft.Data.Sqlite), else the primary code.
        var extended = DbProviderUtils.GetErrorNumber(error, "SqliteExtendedErrorCode") ?? DbProviderUtils.GetErrorNumber(error, "ErrorCode");
        var primary = DbProviderUtils.GetErrorNumber(error, "SqliteErrorCode") ?? DbProviderUtils.GetErrorNumber(error, "ResultCode") ?? extended & 0xFF;
        return extended switch
        {
            2067 or 1555 => DmDatabaseErrorKind.UniqueViolation,
            787 => DmDatabaseErrorKind.ForeignKeyViolation,
            1299 => DmDatabaseErrorKind.NotNullViolation,
            275 => DmDatabaseErrorKind.CheckViolation,
            _ => primary switch
            {
                // SQLITE_CONSTRAINT without its extended code (System.Data.SQLite by default): the message says which.
                19 => error.Message switch
                {
                    var m when m.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase) => DmDatabaseErrorKind.UniqueViolation,
                    var m when m.Contains("FOREIGN KEY constraint", StringComparison.OrdinalIgnoreCase) => DmDatabaseErrorKind.ForeignKeyViolation,
                    var m when m.Contains("NOT NULL constraint", StringComparison.OrdinalIgnoreCase) => DmDatabaseErrorKind.NotNullViolation,
                    var m when m.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase) => DmDatabaseErrorKind.CheckViolation,
                    _ => DmDatabaseErrorKind.Unknown,
                },
                5 or 6 => DmDatabaseErrorKind.Timeout, // SQLITE_BUSY, SQLITE_LOCKED
                3 => DmDatabaseErrorKind.PermissionDenied, // SQLITE_PERM
                14 => DmDatabaseErrorKind.ConnectionFailed, // SQLITE_CANTOPEN
                18 or 25 => DmDatabaseErrorKind.ValueOutOfRange, // SQLITE_TOOBIG, SQLITE_RANGE
                20 => DmDatabaseErrorKind.InvalidValue, // SQLITE_MISMATCH
                1 when error.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase)
                    || error.Message.Contains("no such column", StringComparison.OrdinalIgnoreCase) => DmDatabaseErrorKind.ObjectNotFound,
                _ => DmDatabaseErrorKind.Unknown,
            },
        };
    }

    /// <inheritdoc/>
    protected override IDatabaseMethods CreateMethodsCore() => new SqliteMethods();
}
