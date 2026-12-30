using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual async Task<bool> AlterColumnCollationIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string collation,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(collation);
        collation = collation.Trim();

        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        var existing = table?.Columns.Find(c => c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            return false;
        }

        if (existing.StoredCollation is null)
        {
            throw new ChangeRefusedException(
                $"Column '{columnName}' of table '{tableName}' cannot have a collation, because its type is "
                    + $"{existing.GetProviderDataType(ProviderType)}."
            );
        }

        if (!HasCollation(collation, existing))
        {
            await ReplaceCollationAsync(db, table!, existing, collation, tx, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc/>
    public virtual bool HasCollation(string collation, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(collation);
        ArgumentNullException.ThrowIfNull(stored);
        return collation.Equals(stored.StoredCollation, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gives a column another collation.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table in the database.</param>
    /// <param name="existing">The column in the database.</param>
    /// <param name="collation">The name of the new collation.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task ReplaceCollationAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        string collation,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException($"{ProviderType} cannot change the collation of a column.");

    [GeneratedRegex(@"\A[A-Za-z0-9_]+\z")]
    private static partial Regex CollationName();
}
