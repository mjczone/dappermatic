using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    /// <remarks>A column that is declared as serial numbers its rows, also when the model does not say so.</remarks>
    public override bool HasSameAutoIncrement(DmColumn declared, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);
        var type =
            declared.GetProviderDataType(ProviderType) ?? declared.GetProviderDataType(DbProviderType.Other);
        return (stored.IsAutoIncrement && !declared.IsAutoIncrement && IsSerialType(type))
            || base.HasSameAutoIncrement(declared, stored);
    }

    /// <inheritdoc/>
    /// <remarks>The definition of a serial column cannot say how its sequence counts.</remarks>
    protected override async Task CompleteAutoIncrementAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.AutoIncrementStart is null && column.AutoIncrementStep is null)
        {
            return;
        }

        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (!IsSerialType(SqlColumnType(column, dbVersion)))
        {
            return;
        }

        var (sql, parameters) = SqlGetSequenceOfColumn(schemaName, tableName, column.ColumnName);
        var sequence = await ExecuteScalarAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(db, SqlAlterSequence(sequence!, column), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks PostgreSQL-specific metadata for auto-increment indicators.
    /// </summary>
    /// <param name="metadata">Provider-specific metadata object.</param>
    /// <returns>True if the metadata indicates auto-increment, false otherwise.</returns>
    protected override bool CheckProviderSpecificAutoIncrement(object metadata)
    {
        // PostgreSQL uses is_identity flag or attidentity column
        return metadata switch
        {
            bool isIdentity => isIdentity,
            int isIdentity => isIdentity == 1,
            string attidentity => !string.IsNullOrWhiteSpace(attidentity),
            _ => false,
        };
    }

    private static bool IsSerialType(string? columnType) =>
        (columnType ?? string.Empty).Contains("serial", StringComparison.OrdinalIgnoreCase);
}
