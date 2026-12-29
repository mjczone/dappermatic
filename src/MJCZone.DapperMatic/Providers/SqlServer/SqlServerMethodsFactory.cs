using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Interfaces;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// Factory class for creating SQL Server specific database methods.
/// </summary>
public class SqlServerMethodsFactory : DatabaseMethodsFactoryBase
{
    /// <summary>
    /// Determines whether the specified connection supports custom handling.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns><c>true</c> if the connection supports custom handling; otherwise, <c>false</c>.</returns>
    public virtual bool SupportsConnectionCustom(IDbConnection db) => false;

    /// <summary>
    /// Determines whether the specified connection is supported.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns><c>true</c> if the connection is supported; otherwise, <c>false</c>.</returns>
    public override bool SupportsConnection(IDbConnection db)
    {
        var typeName = db.GetType().FullName;
        return SupportsConnectionCustom(db)
            || (typeName == "System.Data.SqlClient.SqlConnection")
            || (typeName == "System.Data.SqlServerCe.SqlCeConnection")
            || (typeName == "Microsoft.Data.SqlClient.SqlConnection");
    }

    /// <inheritdoc/>
    public override DmDatabaseErrorKind? ClassifyError(DbException error)
    {
        var type = error.GetType().FullName ?? string.Empty;
        if (
            !type.StartsWith("Microsoft.Data.SqlClient", StringComparison.Ordinal)
            && !type.StartsWith("System.Data.SqlClient", StringComparison.Ordinal)
        )
        {
            return null;
        }

        return DbProviderUtils.GetErrorNumber(error, "Number") switch
        {
            2627 or 2601 => DmDatabaseErrorKind.UniqueViolation,
            547 => error.Message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase)
                ? DmDatabaseErrorKind.CheckViolation
                : DmDatabaseErrorKind.ForeignKeyViolation,
            515 => DmDatabaseErrorKind.NotNullViolation,
            8152 or 2628 or 8115 or 220 => DmDatabaseErrorKind.ValueOutOfRange,
            245 or 8114 or 241 or 242 or 295 or 8169 => DmDatabaseErrorKind.InvalidValue,
            1205 => DmDatabaseErrorKind.Deadlock,
            -2 or 1222 => DmDatabaseErrorKind.Timeout,
            229 or 230 or 262 or 300 => DmDatabaseErrorKind.PermissionDenied,
            208 or 207 or 2812 or 4902 => DmDatabaseErrorKind.ObjectNotFound,
            4060 or 18456 or 53 or 40 or 10054 or 10060 or 233 or 40613 => DmDatabaseErrorKind.ConnectionFailed,
            _ => DmDatabaseErrorKind.Unknown,
        };
    }

    /// <summary>
    /// Creates the core database methods for SQL Server.
    /// </summary>
    /// <returns>The SQL Server specific database methods.</returns>
    protected override IDatabaseMethods CreateMethodsCore() => new SqlServerMethods();
}
