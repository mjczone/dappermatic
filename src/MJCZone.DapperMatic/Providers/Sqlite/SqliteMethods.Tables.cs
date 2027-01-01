using System.Data;
using System.Data.Common;
using System.Text;
using MJCZone.DapperMatic.Models;

// ReSharper disable LoopCanBeConvertedToQuery
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override async Task<List<DmTable>> GetTablesAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var where = string.IsNullOrWhiteSpace(tableNameFilter) ? null : ToLikeString(tableNameFilter);

        var sql = new StringBuilder();
        sql.AppendLine(
            """
            SELECT name as table_name, sql as table_sql
                            FROM sqlite_master
                            WHERE type = 'table' AND name NOT LIKE 'sqlite\_%' ESCAPE '\'
            """
        );
        if (!string.IsNullOrWhiteSpace(where))
        {
            sql.AppendLine(" AND name LIKE @where ESCAPE '!'");
        }

        sql.AppendLine("ORDER BY name");

        var results = await QueryAsync<(string table_name, string table_sql)>(
                db,
                sql.ToString(),
                new { where },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var tables = new List<DmTable>();
        foreach (var result in results)
        {
            var table = SqliteSqlParser.ParseCreateTableStatement(result.table_sql, GetDotnetTypeOfStoredColumn);

            foreach (var column in table.Columns)
            {
                var sqlType = column.GetProviderDataType(DbProviderType.Sqlite) ?? string.Empty;
                column.IsUnicode =
                    sqlType.StartsWith("nvarchar", StringComparison.OrdinalIgnoreCase)
                    || sqlType.StartsWith("nchar", StringComparison.OrdinalIgnoreCase)
                    || sqlType.StartsWith("ntext", StringComparison.OrdinalIgnoreCase);
            }

            if (table.Columns.Find(c => c.IsAutoIncrement) is { } numbered)
            {
                var (lastSql, parameters) = SqlGetLastAutoIncrement(table.TableName);
                var last = await ExecuteScalarAsync<long?>(
                        db,
                        lastSql,
                        parameters,
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                SetStoredAutoIncrement(numbered, last + 1, null);
            }

            tables.Add(table);
        }

        // attach indexes to tables
        var indexes = await GetIndexesInternalAsync(db, schemaName, tableNameFilter, null, tx, cancellationToken)
            .ConfigureAwait(false);

        if (indexes.Count <= 0)
        {
            return tables;
        }

        foreach (var table in tables)
        {
            table.Indexes = indexes
                .Where(i => i.TableName.Equals(table.TableName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (table.Indexes.Count <= 0)
            {
                continue;
            }

            foreach (var column in table.Columns)
            {
                var providerDataType = column.GetProviderDataType(DbProviderType.Sqlite);

                // Apply standardized auto-increment detection
                column.IsAutoIncrement = DetermineIsAutoIncrement(column, column.IsAutoIncrement, providerDataType);

                column.IsIndexed = table.Indexes.Any(i =>
                    i.Columns.Any(c => c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase))
                );
                if (column is { IsIndexed: true, IsUnique: false })
                {
                    // Only set IsUnique = true if the column is part of a SINGLE-COLUMN unique index
                    // Columns in composite unique indexes should remain nullable
                    column.IsUnique = table
                        .Indexes.Where(i => i is { IsUnique: true, Condition: null, Columns.Count: 1 })
                        .Any(i =>
                            i.Columns.Any(c =>
                                c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)
                            )
                        );
                }
            }
        }

        return tables;
    }

    /// <summary>
    /// Truncates the table if it exists asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was truncated, otherwise false.</returns>
    public override async Task<bool> TruncateTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        (_, tableName, _) = NormalizeNames(schemaName, tableName);

        // Deleting all rows can take a while and fires triggers, so the table is dropped and created again. SQLite drops
        // its indexes and triggers with it, so they are created again too.
        return await InTransactionAsync(
                db,
                tx,
                async own =>
                {
                    var statements = await GetTableStatementsAsync(db, tableName, own, cancellationToken)
                        .ConfigureAwait(false);
                    await DropTableIfExistsAsync(db, schemaName, tableName, own, cancellationToken)
                        .ConfigureAwait(false);
                    foreach (var (_, _, sql) in statements)
                    {
                        await ExecuteAsync(db, sql, tx: own, cancellationToken: cancellationToken)
                            .ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes internally asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes.</returns>
    protected override async Task<List<DmIndex>> GetIndexesInternalAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var whereTableLike = string.IsNullOrWhiteSpace(tableNameFilter) ? null : ToLikeString(tableNameFilter);
        var whereIndexLike = string.IsNullOrWhiteSpace(indexNameFilter) ? null : ToLikeString(indexNameFilter);

        var sql = $"""

                            SELECT DISTINCT
                                m.name AS table_name,
                                il.name AS index_name,
                                il."unique" AS is_unique,
                                ii.seqno AS key_number,
                                ii.name AS column_name,
                                ii.DESC AS is_descending,
                                i.sql AS index_sql
                            FROM sqlite_schema AS m,
                                pragma_index_list(m.name) AS il,
                                pragma_index_xinfo(il.name) AS ii,
                                sqlite_schema AS i
                            WHERE m.type='table'
                                AND i.type = 'index' AND i.name = il.name
                                AND ii.key = 1
                                AND il.origin = 'c'
                                {(
                string.IsNullOrWhiteSpace(whereTableLike) ? null : " AND m.name LIKE @whereTableLike ESCAPE '!'"
            )}
                                {(
                string.IsNullOrWhiteSpace(whereIndexLike) ? null : " AND il.name LIKE @whereIndexLike ESCAPE '!'"
            )}
                            ORDER BY m.name, il.name, ii.seqno
            """;

        var results = await QueryAsync<(
            string table_name,
            string index_name,
            bool is_unique,
            int key_number,
            string? column_name,
            bool is_descending,
            string index_sql
        )>(db, sql, new { whereTableLike, whereIndexLike }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. results
                .GroupBy(r => (r.table_name, r.index_name))
                .Select(g =>
                {
                    var definition = SqliteIndexDefinition.Parse(g.First().index_sql);
                    var collations = g.Select(r => r.column_name is null ? null : definition.GetCollation(r.key_number))
                        .ToList();
                    var index = new DmSqliteIndex(
                        null,
                        g.Key.table_name,
                        g.Key.index_name,
                        [
                            .. g.Select(r =>
                            {
                                var order = r.is_descending ? DmColumnOrder.Descending : DmColumnOrder.Ascending;
                                return r.column_name is null
                                    ? DmOrderedColumn.FromExpression(definition.Keys[r.key_number], order)
                                    : new DmOrderedColumn(r.column_name, order);
                            }),
                        ],
                        g.First().is_unique
                    )
                    {
                        Condition = definition.Condition,
                        Collations = collations.TrueForAll(c => c is null) ? [] : collations,
                    };

                    // An index that every database can have is not one for SQLite only
                    return index.GetFeatures().Any() ? index : index.ToShared();
                }),
        ];
    }

    /// <summary>
    /// Alters the table using recreate table strategy asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="validateTable">The validate table function.</param>
    /// <param name="change">Changes the definition of the table.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="newIndexes">The indexes to create after the change, besides those of the existing table.</param>
    /// <param name="droppedIndexes">The names of the indexes not to create again.</param>
    /// <param name="autoIncrementStart">The first number of a new auto-incremented column, or null.</param>
    /// <returns>True if the table was altered, otherwise false.</returns>
    private async Task<bool> AlterTableUsingRecreateTableStrategyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        Func<DmTable, bool>? validateTable,
        Action<DmTable, SqliteTableDefinition> change,
        IDbTransaction? tx,
        CancellationToken cancellationToken,
        List<DmIndex>? newIndexes = null,
        List<string>? droppedIndexes = null,
        long? autoIncrementStart = null
    )
    {
        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);

        if (table == null)
        {
            return false;
        }

        if (validateTable != null && !validateTable(table))
        {
            return false;
        }

        var statements = await GetTableStatementsAsync(db, table.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        var existing = SqliteTableDefinition.Parse(statements[0].Sql);
        if (existing.IsVirtual)
        {
            throw new NotSupportedException($"DapperMatic cannot change the SQLite virtual table '{tableName}'.");
        }

        var updated = SqliteTableDefinition.Parse(statements[0].Sql);
        change(table, updated);

        await AlterTableUsingRecreateTableStrategyAsync(
                db,
                existing,
                updated,
                newIndexes,
                droppedIndexes,
                autoIncrementStart,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Gets the statements that created a table, its indexes and its triggers, in this order.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The type of each object, as SQLite calls it, its name, and its statement.</returns>
    private async Task<List<(string Type, string Name, string Sql)>> GetTableStatementsAsync(
        IDbConnection db,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetTableStatements(tableName);
        return await QueryAsync<(string Type, string Name, string Sql)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Alters the table using recreate table strategy asynchronously.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="existingTable">The definition of the existing table.</param>
    /// <param name="updatedTable">The changed definition.</param>
    /// <param name="newIndexes">The indexes to create after the change, besides those of the existing table.</param>
    /// <param name="droppedIndexes">The names of the indexes not to create again.</param>
    /// <param name="autoIncrementStart">The first number of a new auto-incremented column, or null.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private async Task AlterTableUsingRecreateTableStrategyAsync(
        IDbConnection db,
        SqliteTableDefinition existingTable,
        SqliteTableDefinition updatedTable,
        List<DmIndex>? newIndexes,
        List<string>? droppedIndexes,
        long? autoIncrementStart,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var tableName = existingTable.TableName;
        var tempTableName = $"{tableName}_tmp_{Guid.NewGuid():N}";

        if (db is DbConnection dbc)
        {
            if (db.State != ConnectionState.Open)
            {
                await dbc.OpenAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            if (db.State != ConnectionState.Open)
            {
                db.Open();
            }
        }

        // Remember the connection's setting so it is restored as it was, rather than forced on.
        var foreignKeysWereOn =
            await ExecuteScalarAsync<long>(db, "PRAGMA foreign_keys", tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) == 1;

        // disable foreign key constraints temporarily
        await ExecuteAsync(db, "PRAGMA foreign_keys = 0", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // SQLite ignores PRAGMA foreign_keys inside a transaction, so with the caller's transaction open the
        // keys are still enforced. Dropping the table below would then fire the foreign keys of every other
        // table that references it: ON DELETE CASCADE rows are deleted with no error, and NO ACTION rows
        // fail the drop. Refuse instead of losing data. A table referenced only by itself is safe, because
        // its own rows are copied out before the drop and copied back after.
        if (
            foreignKeysWereOn
            && await ExecuteScalarAsync<long>(db, "PRAGMA foreign_keys", tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) == 1
        )
        {
            var referencingTables = await QueryAsync<string>(
                    db,
                    """
                    SELECT DISTINCT m.name
                    FROM sqlite_master m
                    JOIN pragma_foreign_key_list(m.name) p
                    WHERE m.type = 'table'
                      AND m.name <> @tableName COLLATE NOCASE
                      AND p."table" = @tableName COLLATE NOCASE
                    ORDER BY m.name
                    """,
                    new { tableName },
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);

            if (referencingTables.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Cannot alter table '{tableName}' inside a transaction while foreign keys are enforced. "
                        + "SQLite makes this change by rebuilding the table, and it cannot switch foreign keys off "
                        + "once a transaction has begun, so dropping the old table would delete or block rows in "
                        + $"{string.Join(", ", referencingTables.Select(t => $"'{t}'"))}. Make the change without a "
                        + "transaction, or run PRAGMA foreign_keys = 0 before beginning the transaction."
                );
            }
        }

        // Only create a new transaction if one wasn't provided
        IDbTransaction? innerTx = null;
        bool shouldCommit = false;

        if (tx != null)
        {
            // Use the existing transaction
            innerTx = (DbTransaction)tx;
        }
        else if (db is DbConnection dbcc)
        {
            // Create a new transaction only if none exists
            innerTx = await dbcc.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            shouldCommit = true;
        }
        else
        {
            innerTx = db.BeginTransaction();
            shouldCommit = true;
        }

        var savepoint = NewSavepoint()!.Value;

        // In the caller's transaction, a failure part-way must not leave the table half rebuilt for the caller to commit.
        if (!shouldCommit)
        {
            await ExecuteAsync(db, savepoint.Save, tx: innerTx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            // SQLite deletes a table's indexes and triggers with the table, so they are created again once it is rebuilt.
            var statements = await GetTableStatementsAsync(db, tableName, innerTx, cancellationToken)
                .ConfigureAwait(false);
            var indexes = statements
                .Where(o => o.Type == "index" && droppedIndexes?.Contains(o.Name, StringComparer.OrdinalIgnoreCase) != true)
                .Select(o => o.Sql)
                .ToList();
            var triggers = statements.Where(o => o.Type == "trigger").Select(o => o.Sql).ToList();

            // SQLite creates a trigger that uses a missing column without complaint, and then every write that fires
            // it fails. A trigger that did not work before the change is not this change's doing.
            var checkTriggers =
                triggers.Count > 0
                && existingTable.ColumnNames.Except(updatedTable.ColumnNames, StringComparer.OrdinalIgnoreCase).Any()
                && await FindTriggerErrorAsync(db, existingTable, innerTx, cancellationToken).ConfigureAwait(false)
                    is null;

            // SQLite forgets this with the table, and would give the number of a deleted row to a new one
            long? lastAutoIncrement = null;
            if (existingTable.HasAutoIncrement && updatedTable.HasAutoIncrement)
            {
                var (sql, parameters) = SqlGetLastAutoIncrement(tableName);
                lastAutoIncrement = await ExecuteScalarAsync<long?>(
                        db,
                        sql,
                        parameters,
                        tx: innerTx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            // create a temporary table from the existing table's data
            await ExecuteAsync(
                    db,
                    SqlCopyToTemporaryTable(tableName, tempTableName),
                    tx: innerTx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);

            // drop the old table
            await ExecuteAsync(db, SqlDropStoredTable(tableName), tx: innerTx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            await ExecuteAsync(db, updatedTable.ToSql(), tx: innerTx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            // before the rows are copied, because they get their numbers in a new column then
            lastAutoIncrement ??= autoIncrementStart - 1;
            if (lastAutoIncrement is { } last)
            {
                var (sql, parameters) = SqlSetLastAutoIncrement(tableName, last);
                await ExecuteAsync(db, sql, parameters, tx: innerTx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            // copy the rows of the columns that exist in both tables; SQLite computes the generated columns
            var columnNamesInBothTables = existingTable
                .ColumnNames.Intersect(updatedTable.WritableColumnNames, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (columnNamesInBothTables.Length > 0)
            {
                await ExecuteAsync(
                        db,
                        SqlCopyRows(tempTableName, tableName, columnNamesInBothTables),
                        tx: innerTx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            foreach (var index in indexes)
            {
                await ExecuteAsync(db, index, tx: innerTx, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            foreach (var index in newIndexes ?? [])
            {
                await CreateIndexIfNotExistsAsync(db, index, innerTx, cancellationToken).ConfigureAwait(false);
            }

            // after the rows are copied back, so that copying them does not fire the triggers
            foreach (var trigger in triggers)
            {
                await ExecuteAsync(db, trigger, tx: innerTx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            if (
                checkTriggers
                && await FindTriggerErrorAsync(db, updatedTable, innerTx, cancellationToken).ConfigureAwait(false)
                    is { } triggerError
            )
            {
                throw new InvalidOperationException(
                    $"Cannot change table '{tableName}', because one of its triggers would stop working: {triggerError.Message} "
                        + "Drop or change the trigger first.",
                    triggerError
                );
            }

            // drop the temp table
            await ExecuteAsync(db, SqlDropStoredTable(tempTableName), tx: innerTx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            // commit the transaction only if we created it
            if (shouldCommit)
            {
                if (innerTx is DbTransaction dbTransaction)
                {
                    await dbTransaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    innerTx.Commit();
                }
            }

            if (!shouldCommit)
            {
                await ExecuteAsync(db, savepoint.Release!, tx: innerTx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            if (!shouldCommit)
            {
                try
                {
                    await ExecuteAsync(
                            db,
                            $"{savepoint.Rollback}; {savepoint.Release}",
                            tx: innerTx,
                            cancellationToken: CancellationToken.None
                        )
                        .ConfigureAwait(false);
                }
                catch (DbException)
                {
                    // SQLite ends the whole transaction on some errors, such as a full disk. The first error is the one
                    // worth reporting.
                }
            }

            // rollback only if we created the transaction
            if (shouldCommit && innerTx != null)
            {
                if (innerTx is DbTransaction dbTransaction)
                {
                    await dbTransaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    innerTx.Rollback();
                }
            }
            throw;
        }
        finally
        {
            // dispose only if we created the transaction
            if (shouldCommit && innerTx != null)
            {
                if (innerTx is DbTransaction dbTransaction)
                {
                    await dbTransaction.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    innerTx.Dispose();
                }
            }

            // restore the connection's foreign key setting
            await ExecuteAsync(
                    db,
                    foreignKeysWereOn ? "PRAGMA foreign_keys = 1" : "PRAGMA foreign_keys = 0",
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Finds out whether any trigger on a table fails to compile, without running it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The definition of the table.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>SQLite's error, or null when every trigger compiles.</returns>
    private async Task<DbException?> FindTriggerErrorAsync(
        IDbConnection db,
        SqliteTableDefinition table,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        try
        {
            foreach (var statement in SqlCompileTriggers(table.TableName, table.WritableColumnNames))
            {
                await ExecuteAsync(db, statement, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        catch (DbException exception)
        {
            return exception;
        }
    }
}
