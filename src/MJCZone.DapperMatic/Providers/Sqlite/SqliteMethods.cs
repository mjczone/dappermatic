using System.Data;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// Provides SQLite specific database methods.
/// </summary>
public partial class SqliteMethods : DatabaseMethodsBase<SqliteProviderTypeMap>, ISqliteMethods
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteMethods"/> class.
    /// </summary>
    internal SqliteMethods()
        : base(DbProviderType.Sqlite) { }

    /// <inheritdoc/>
    public override char[] QuoteChars => ['"'];

    /// <inheritdoc/>
    protected override string DefaultSchema => string.Empty;

    /// <inheritdoc/>
    public override async Task<Version> GetDatabaseVersionAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        // sample output: 3.44.1
        const string sql = "SELECT sqlite_version()";
        var versionString =
            await ExecuteScalarAsync<string>(db, sql, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) ?? string.Empty;
        return DbProviderUtils.ExtractVersionFromVersionString(versionString);
    }

    /// <inheritdoc/>
    /// <remarks>SQLite accepts any words as a type, and then only its affinity matters.</remarks>
    protected override DotnetTypeDescriptor GetDotnetTypeOfStoredColumn(string sqlType)
    {
        var isKnown = ProviderTypeMap.TryGetDotnetTypeDescriptorMatchingFullSqlTypeName(sqlType, out _);
        return base.GetDotnetTypeOfStoredColumn(isKnown ? sqlType : GetAffinityType(sqlType));
    }

    /// <inheritdoc />
    protected override IProviderDataTypeRegistry GetDataTypeRegistry()
    {
        return new SqliteDataTypeRegistry();
    }

    // See: https://www.sqlite.org/datatype3.html#determination_of_column_affinity
    private static string GetAffinityType(string sqlType)
    {
        bool Has(string part) => sqlType.Contains(part, StringComparison.OrdinalIgnoreCase);
        return Has("INT") ? SqliteTypes.sql_integer
            : Has("CHAR") || Has("CLOB") || Has("TEXT") ? SqliteTypes.sql_text
            : Has("BLOB") ? SqliteTypes.sql_blob
            : Has("REAL") || Has("FLOA") || Has("DOUB") ? SqliteTypes.sql_real
            : SqliteTypes.sql_numeric;
    }
}
