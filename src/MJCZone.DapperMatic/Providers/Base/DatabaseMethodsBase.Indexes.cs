using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Checks if an index exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public virtual async Task<bool> DoesIndexExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await GetIndexAsync(db, schemaName, tableName, indexName, tx, cancellationToken).ConfigureAwait(false)
            != null;
    }

    /// <summary>
    /// Checks if an index exists on a specific column in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists on the column, otherwise false.</returns>
    public virtual async Task<bool> DoesIndexExistOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return (
                await GetIndexesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Count > 0;
    }

    /// <summary>
    /// Creates an index if it does not already exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The index details.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public virtual async Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(index);
        if (string.IsNullOrWhiteSpace(index.IndexName))
        {
            throw new ArgumentException("Index name is required.", nameof(index));
        }

        RequireSupportedNames(index.SchemaName, index.TableName, "index", index.IndexName);

        if (
            await DoesIndexExistAsync(db, index.SchemaName, index.TableName, index.IndexName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        if (await ResolveIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false) is not { } supported)
        {
            return false;
        }

        await ExecuteAsync(db, SqlCreateIndex(supported), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Creates an index if it does not already exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public virtual Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateIndexIfNotExistsAsync(
            db,
            new DmIndex(schemaName, tableName, indexName, columns, isUnique)
            {
                IncludedColumns = [.. includedColumns ?? []],
                Condition = condition,
            },
            tx,
            cancellationToken
        );

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The new definition of the index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public virtual async Task<bool> AlterIndexIfExistsAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(index);
        if (
            !await DoesIndexExistAsync(db, index.SchemaName, index.TableName, index.IndexName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        if (await ResolveIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false) is not { } supported)
        {
            return false;
        }

        await ReplaceIndexAsync(db, supported, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public virtual Task<bool> AlterIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        AlterIndexIfExistsAsync(
            db,
            new DmIndex(schemaName, tableName, indexName, columns, isUnique)
            {
                IncludedColumns = [.. includedColumns ?? []],
                Condition = condition,
            },
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the index that DapperMatic creates on this database for a declared index.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The declared index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The index, which is null when the database cannot have it, and a note that says what the database does not support,
    /// which is null when it supports everything.
    /// </returns>
    public virtual async Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (index.ProviderType is { } provider && provider != ProviderType)
        {
            return (null, $"it is only for {provider}");
        }

        var columns = index.Columns;
        if (
            columns.Exists(c => c.Expression is not null)
            && !await SupportsIndexExpressionsAsync(db, tx, cancellationToken).ConfigureAwait(false)
        )
        {
            return (null, "this database does not support expressions in an index");
        }

        var notes = new List<string>();
        var condition = string.IsNullOrWhiteSpace(index.Condition)
            ? null
            : SqlExpressionText.StripParentheses(index.Condition);
        if (
            condition is not null
            && !await SupportsIndexConditionsAsync(db, tx, cancellationToken).ConfigureAwait(false)
        )
        {
            if (index.IsUnique)
            {
                return (
                    null,
                    "this database does not support conditions on indexes, and without its condition a unique index would refuse valid rows"
                );
            }

            condition = null;
            notes.Add("without its condition, because this database does not support conditions on indexes");
        }

        var includedColumns = index.IncludedColumns;
        if (
            includedColumns.Count > 0
            && !await SupportsIncludedColumnsAsync(db, tx, cancellationToken).ConfigureAwait(false)
        )
        {
            includedColumns = [];
            notes.Add("without its included columns, because this database does not support them");
        }

        if (
            columns.Exists(c => c.Order == DmColumnOrder.Descending)
            && !await SupportsDescendingIndexesAsync(db, tx, cancellationToken).ConfigureAwait(false)
        )
        {
            columns = [.. columns.Select(c => new DmOrderedColumn(c.ColumnName) { Expression = c.Expression })];
        }

        var supported = index.With(columns, includedColumns, condition);
        ValidateIndexExpressions(supported);
        return (supported, notes.Count == 0 ? null : string.Join("; ", notes));
    }

    /// <summary>
    /// Determines whether a stored index is the same as a declared one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="declared">The declared index, as <see cref="GetSupportedIndexAsync"/> returns it.</param>
    /// <param name="stored">The stored index, with the name that its table has in the database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// <c>true</c> if they are the same, <c>false</c> if they differ, or null if the database does not let DapperMatic compare
    /// their expressions.
    /// </returns>
    public virtual async Task<bool?> IsSameIndexAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        // Names that DapperMatic gives are normalized, so the declared ones can have other characters
        bool IsSameName(string a, string b) =>
            a.Equals(b, StringComparison.OrdinalIgnoreCase)
            || NormalizeName(a).Equals(NormalizeName(b), StringComparison.OrdinalIgnoreCase);

        if (
            // An index for every database says nothing about what only one has. The stored one is not the same then.
            (declared.ProviderType is null && stored.ProviderType is not null)
            || declared.IsUnique != stored.IsUnique
            || declared.Condition is null != stored.Condition is null
            || declared.Columns.Count != stored.Columns.Count
            || declared
                .Columns.Zip(stored.Columns)
                .Any(c =>
                    c.First.Order != c.Second.Order
                    || c.First.Expression is null != c.Second.Expression is null
                    || !IsSameName(c.First.ColumnName, c.Second.ColumnName)
                )
            || declared.IncludedColumns.Count != stored.IncludedColumns.Count
            || !declared.IncludedColumns.TrueForAll(c => stored.IncludedColumns.Exists(s => IsSameName(c, s)))
        )
        {
            return false;
        }

        return HaveSameExpressions(declared, stored) && HaveSameFeatures(declared, stored)
            ? true
            : await HasSameStoredExpressionsAsync(db, declared, stored, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Retrieves an index from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The index details, or null if the index does not exist.</returns>
    public virtual async Task<DmIndex?> GetIndexAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(indexName))
        {
            throw new ArgumentException("Index name is required.", nameof(indexName));
        }

        var indexes = await GetIndexesAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
        return indexes.Find(i => i.IndexName == NormalizeName(indexName)) ?? indexes.FirstOrDefault();
    }

    /// <summary>
    /// Retrieves a list of indexes from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">An optional filter for the index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes.</returns>
    public virtual async Task<List<DmIndex>> GetIndexesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        (schemaName, tableName, _) = NormalizeNames(schemaName, tableName);

        return await GetIndexesInternalAsync(
                db,
                schemaName,
                tableName,
                string.IsNullOrWhiteSpace(indexNameFilter) ? null : indexNameFilter,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Retrieves a list of index names on a specific column from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names.</returns>
    public virtual async Task<List<string>> GetIndexNamesOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return (
            await GetIndexesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
            .Select(x => x.IndexName)
            .ToList();
    }

    /// <summary>
    /// Retrieves a list of index names from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">An optional filter for the index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names.</returns>
    public virtual async Task<List<string>> GetIndexNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return (
            await GetIndexesAsync(db, schemaName, tableName, indexNameFilter, tx, cancellationToken)
                .ConfigureAwait(false)
        )
            .Select(x => x.IndexName)
            .ToList();
    }

    /// <summary>
    /// Retrieves a list of indexes on a specific column from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes.</returns>
    public virtual async Task<List<DmIndex>> GetIndexesOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(columnName))
        {
            throw new ArgumentException("Column name is required.", nameof(columnName));
        }

        var indexes = await GetIndexesAsync(db, schemaName, tableName, null, tx, cancellationToken)
            .ConfigureAwait(false);

        return indexes
            .Where(c => c.Columns.Any(x => x.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>
    /// Drops an index if it exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was dropped, otherwise false.</returns>
    public virtual async Task<bool> DropIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !await DoesIndexExistAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        var sql = SqlDropIndex(schemaName, tableName, indexName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Drops indexes on a specific column if they exist in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if any indexes were dropped, otherwise false.</returns>
    public virtual async Task<bool> DropIndexesOnColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var indexNames = await GetIndexNamesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);

        if (indexNames.Count == 0)
        {
            return false;
        }

        foreach (var indexName in indexNames)
        {
            var sql = SqlDropIndex(schemaName, tableName, indexName);
            await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Renames an index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The current name.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public virtual async Task<bool> RenameIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        string newIndexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newIndexName);
        RequireSupportedName("index", newIndexName, tableName);

        if (
            !await DoesIndexExistAsync(db, schemaName, tableName, indexName, tx, cancellationToken).ConfigureAwait(false)
            || await DoesIndexExistAsync(db, schemaName, tableName, newIndexName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await RenameIndexAsync(db, schemaName, tableName, indexName, newIndexName, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Replaces an index that is known to exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The new index, which has only what the database supports.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task ReplaceIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        async Task<bool> ReplaceAsync(IDbTransaction? transaction)
        {
            await DropOnlyIndexIfExistsAsync(
                    db,
                    index.SchemaName,
                    index.TableName,
                    index.IndexName,
                    transaction,
                    cancellationToken
                )
                .ConfigureAwait(false);
            await ExecuteAsync(db, SqlCreateIndex(index), tx: transaction, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        return InTransactionAsync(db, tx, ReplaceAsync, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Determines whether the database would store the expressions of a declared index as it stored those of another index.
    /// Databases rewrite expressions, so their text is not comparable as it was declared.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="declared">The declared index.</param>
    /// <param name="stored">The stored index, which is the same but for the text of its expressions.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// <c>true</c> if it would, <c>false</c> if not or if it refuses the declared index, or null if they cannot be compared.
    /// </returns>
    protected virtual Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.FromResult<bool?>(false);

    /// <summary>
    /// Refuses an index with an expression that could contain more than an expression.
    /// </summary>
    /// <param name="index">The index.</param>
    protected void ValidateIndexExpressions(DmIndex index)
    {
        foreach (var expression in index.Columns.Select(c => c.Expression).Append(index.Condition).OfType<string>())
        {
            ValidateExpression(expression);
        }
    }

    /// <summary>
    /// Determines whether two indexes have the same features of one database, to the letter.
    /// </summary>
    /// <param name="left">The first index.</param>
    /// <param name="right">The second index.</param>
    /// <returns><c>true</c> if they do; otherwise, <c>false</c>.</returns>
    protected static bool HaveSameFeatures(DmIndex left, DmIndex right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return left.GetFeatures().SequenceEqual(right.GetFeatures());
    }

    /// <summary>
    /// Determines whether two indexes have the same expressions and the same condition, to the letter.
    /// </summary>
    /// <param name="left">The first index.</param>
    /// <param name="right">The second index.</param>
    /// <returns><c>true</c> if they do; otherwise, <c>false</c>.</returns>
    protected static bool HaveSameExpressions(DmIndex left, DmIndex right) =>
        left.Condition == right.Condition
        && left.Columns.Select(c => c.Expression).SequenceEqual(right.Columns.Select(c => c.Expression));

    /// <summary>
    /// Renames an index that is known to exist, with the new name known to be free.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The current name.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// There is no portable statement for this, so every provider overrides it.
    /// </remarks>
    protected virtual Task RenameIndexAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        string newIndexName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        throw new NotSupportedException($"Renaming an index is not implemented for {ProviderType}.");
    }

    /// <summary>
    /// Gets the index that can be created for a declared one: its keys resolved, and only with what the database supports.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The declared index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The index, or null when the database cannot have it.</returns>
    protected async Task<DmIndex?> ResolveIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(index);
        var keys = await ResolveIndexKeysAsync(
                db,
                index.SchemaName,
                index.TableName,
                [.. index.Columns],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        var (supported, _) = await GetSupportedIndexAsync(
                db,
                index.With(keys, index.IncludedColumns, index.Condition),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        if (supported is not null)
        {
            RequireSupportedNames(
                supported.SchemaName,
                supported.TableName,
                "index",
                supported.IndexName,
                GetColumnNames(supported)
            );
        }

        return supported;
    }

    // A name such as lower(email) is an expression, unless the table has such a column
    private async Task<DmOrderedColumn[]> ResolveIndexKeysAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmOrderedColumn[] keys,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (!keys.Any(DmOrderedColumn.CanBeExpression))
        {
            return keys;
        }

        var stored = await GetColumnNamesAsync(db, schemaName, tableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        var columns = keys.Select(k => k.ColumnName)
            .Where(name =>
                stored.Contains(name, StringComparer.OrdinalIgnoreCase)
                || (
                    !name.StartsWith('(')
                    && name.Length > 0
                    && stored.Contains(NormalizeName(name), StringComparer.OrdinalIgnoreCase)
                )
            );
        return [.. DmOrderedColumn.ToIndexKeys(keys, columns)];
    }
}
