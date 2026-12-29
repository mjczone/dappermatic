using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public override Task<bool> SupportsIndexExpressionsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    /// <inheritdoc/>
    public override async Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ValidateIndexFeatures(index);
        var (supported, note) = await base.GetSupportedIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
        if (supported is DmSqlServerIndex { IsClustered: true })
        {
            var (sql, parameters) = SqlGetClusteredIndexName(index.SchemaName, index.TableName);
            var clustered = await ExecuteScalarAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (
                clustered is not null
                && !index
                    .PreviousNames.Append(index.IndexName)
                    .Any(n => NormalizeName(n).Equals(clustered, StringComparison.OrdinalIgnoreCase))
            )
            {
                throw new ArgumentException(
                    $"A table can have only one clustered index, and '{clustered}' is clustered already.",
                    nameof(index)
                );
            }
        }

        if (
            supported is DmSqlServerIndex { IsClustered: true, IsColumnstore: true, Columns.Count: > 0 }
            && await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false) < new Version(16, 0)
        )
        {
            return (supported.With([], [], null), "created without its order, which needs SQL Server 2022 or later");
        }

        return (supported, note);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// One statement drops the old index and creates the new one, so the old one stays if SQL Server refuses, also in a
    /// transaction that DapperMatic does not know of. SQL Server ends the caller's transaction when it finds two equal rows
    /// for a unique index, so they are looked for first.
    /// </remarks>
    protected override async Task ReplaceIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (
            index.IsUnique
            && await ExecuteScalarAsync<int>(db, SqlHasDuplicates(index), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) == 1
        )
        {
            throw new DuplicateRowsException(
                $"The unique index '{index.IndexName}' cannot be created, because some rows have the same values in its columns."
            );
        }

        // The statement cannot turn an index into one of another kind
        var stored = await GetIndexAsync(db, index.SchemaName, index.TableName, index.IndexName, tx, cancellationToken)
            .ConfigureAwait(false);
        if (GetKind(stored) != GetKind(index))
        {
            await base.ReplaceIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
            return;
        }

        await ExecuteAsync(db, SqlReplaceIndex(index), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override void ValidateIndexExpression(string expression) => ValidateCondition(expression);

    /// <inheritdoc/>
    protected override async Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // SQL Server rewrites only the condition
        if (declared.Condition is null || !HaveSameFeatures(declared, stored))
        {
            return false;
        }

        var table = await GetTableAsync(db, stored.SchemaName, stored.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        var columns = (table?.Columns ?? []).Select(c => c.ColumnName).Where(c => declared.UsesInCondition(c)).ToList();

        // SQL Server rewrites the declared condition too, on an empty temporary table. It refuses when a column in it is
        // not there yet.
        string? rewritten = null;
        await TryChangeAsync(
                db,
                async () =>
                    rewritten = await ExecuteScalarAsync<string>(
                            db,
                            SqlRewriteIndexCondition(stored.SchemaName, stored.TableName, columns, declared.Condition),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return rewritten is not null && SqlExpressionText.StripParentheses(rewritten) == stored.Condition;
    }

    private static (bool IsClustered, bool IsColumnstore) GetKind(DmIndex? index) =>
        index is DmSqlServerIndex own ? (own.IsClustered, own.IsColumnstore) : (false, false);

    /// <summary>
    /// Refuses what SQL Server does not accept together, before anything changes.
    /// </summary>
    private static void ValidateIndexFeatures(DmIndex index)
    {
        if (index is not DmSqlServerIndex own)
        {
            return;
        }

        void Refuse(bool isRefused, string reason)
        {
            if (isRefused)
            {
                throw new ArgumentException($"The index '{own.IndexName}' {reason}.", nameof(index));
            }
        }

        var isArchive = own.Compression == DmSqlServerCompression.ColumnstoreArchive;
        Refuse(own.FillFactor is < 0 or > 100, "has a fill factor that is not between 0 and 100");
        Refuse(own.IgnoreDuplicateKeys && !own.IsUnique, "ignores duplicate keys, but is not unique");
        Refuse(own.IgnoreDuplicateKeys && own.Condition is not null, "ignores duplicate keys, which is not possible with a condition");
        Refuse(isArchive && !own.IsColumnstore, "has a compression that is only for a columnstore index");
        Refuse(
            own.IsClustered && (own.Condition is not null || own.IncludedColumns.Count > 0),
            "is clustered, so it has every row and column, and cannot have a condition or included columns"
        );
        Refuse(
            own.IsColumnstore
                && (
                    own.IsUnique
                    || own.IncludedColumns.Count > 0
                    || (own.FillFactor != 0 && own.FillFactor != 100)
                    || own.Compression is DmSqlServerCompression.Row or DmSqlServerCompression.Page
                ),
            "is a columnstore index, which cannot be unique or have included columns, a fill factor, or row or page compression"
        );
        Refuse(own.Columns.Count == 0 && !own.IsClustered, "has no columns");
        Refuse(own.Columns.Count == 0 && !own.IsColumnstore, "has no columns");
    }

    /// <summary>
    /// The refusal of a unique index, found before SQL Server refuses it.
    /// </summary>
    private sealed class DuplicateRowsException : DbException
    {
        public DuplicateRowsException(string message)
            : base(message) { }
    }
}
