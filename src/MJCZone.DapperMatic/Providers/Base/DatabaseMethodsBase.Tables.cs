using System.Data;
using System.Data.Common;
using System.Text;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Checks if a table exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists, otherwise false.</returns>
    public virtual async Task<bool> DoesTableExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlDoesTableExist(schemaName, tableName);

        var result = await ExecuteScalarAsync<int>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return result > 0;
    }

    /// <summary>
    /// Creates tables if they do not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tables">The tables to create.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual async Task CreateTablesIfNotExistsAsync(
        IDbConnection db,
        DmTable[] tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (tables.Any(HasOwnElements))
        {
            // No table is left behind without its policies
            await InTransactionAsync(
                    db,
                    tx,
                    async own =>
                    {
                        await CreateTablesAsync(db, tables, own, cancellationToken).ConfigureAwait(false);
                        return true;
                    },
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            return;
        }

        await CreateTablesAsync(db, tables, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table to create.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    public virtual async Task<bool> CreateTableIfNotExistsAsync(
        IDbConnection db,
        DmTable table,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!HasOwnElements(table))
        {
            return await CreateTableIfNotExistsAsync(db, table, null, tx, cancellationToken).ConfigureAwait(false);
        }

        return await InTransactionAsync(
                db,
                tx,
                async own =>
                {
                    if (
                        await DoesTableExistAsync(db, table.SchemaName, table.TableName, own, cancellationToken)
                            .ConfigureAwait(false)
                    )
                    {
                        return false;
                    }

                    await ApplyElementsBeforeTableAsync(db, table, applyChanges: false, own, cancellationToken)
                        .ConfigureAwait(false);
                    if (!await CreateTableIfNotExistsAsync(db, table, null, own, cancellationToken).ConfigureAwait(false))
                    {
                        return false;
                    }

                    try
                    {
                        await ApplyProviderElementsAsync(
                                db,
                                table,
                                applyChanges: true,
                                applySharedChanges: false,
                                applyDrops: false,
                                own,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }
                    catch (DbException) when (!HasTransactionalSchemaChanges)
                    {
                        // Nothing else undoes it, and the next call would leave a table that exists as it is
                        await DropOnlyTableIfExistsAsync(db, table.SchemaName, table.TableName, own, cancellationToken)
                            .ConfigureAwait(false);
                        throw;
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table to create.</param>
    /// <param name="afterAllTablesConstraints">If NULL, then the foreign keys will get added inline, or as table constraints, otherwise, if a list is passed, they'll get processed outside this function.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    protected virtual async Task<bool> CreateTableIfNotExistsAsync(
        IDbConnection db,
        DmTable table,
        List<DmTable>? afterAllTablesConstraints,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table, nameof(table));
        ArgumentException.ThrowIfNullOrWhiteSpace(table.TableName, nameof(table.TableName));

        if (table.Columns == null || table.Columns.Count == 0)
        {
            throw new ArgumentException("At least one column is required.", nameof(table));
        }

        // The names are set on the parts below, and the model can be one that DmTableFactory shares
        table = table.ForProvider(ProviderType).Copy();

        RequireSupportedNames(table.SchemaName, table.TableName);

        if (
            await DoesTableExistAsync(db, table.SchemaName, table.TableName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        RequireSupportedNames(table);
        table.Columns.ForEach(c => RequireSupportedAutoIncrement(table, c));

        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);

        var supportsOrderedKeysInConstraints = await SupportsOrderedKeysInConstraintsAsync(
                db,
                tx: tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var (schemaName, tableName, _) = NormalizeNames(table.SchemaName, table.TableName);

        var sql = new StringBuilder();

        var tableConstraints = new DmTable(
            schemaName,
            tableName,
            [],
            table.PrimaryKeyConstraint,
            [.. table.CheckConstraints],
            [.. table.DefaultConstraints],
            [.. table.UniqueConstraints],
            [.. table.ForeignKeyConstraints],
            [.. table.Indexes]
        );

        afterAllTablesConstraints?.Add(tableConstraints);

        // if there are multiple columns with a primary key,
        // we need to add the primary key as a constraint, and not inline
        // with the column definition.
        if (table.PrimaryKeyConstraint == null && table.Columns.Count(c => c.IsPrimaryKey) > 1)
        {
            var pkColumns = table.Columns.Where(c => c.IsPrimaryKey).ToArray();
            var pkConstraintName = DbProviderUtils.GeneratePrimaryKeyConstraintName(
                tableName,
                pkColumns.Select(c => c.ColumnName).ToArray()
            );

            // The column definition builder will detect the primary key constraint is
            // already added and disregard adding it again.
            tableConstraints.PrimaryKeyConstraint = new DmPrimaryKeyConstraint(
                schemaName,
                tableName,
                pkConstraintName,
                [.. pkColumns.Select(c => new DmOrderedColumn(c.ColumnName))]
            );
        }

        for (var i = 0; i < table.Columns.Count; i++)
        {
            sql.AppendLine();
            sql.Append(i == 0 ? "  " : "  , ");

            var column = table.Columns[i];
            column.SchemaName = schemaName;
            column.TableName = tableName;
            column = await GetSupportedColumnAsync(db, column, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (afterAllTablesConstraints != null)
            {
                // the caller of this function wants to process the foreign keys
                // outside this function.
                if (
                    column.IsForeignKey
                    && !string.IsNullOrWhiteSpace(column.ReferencedTableName)
                    && !string.IsNullOrWhiteSpace(column.ReferencedColumnName)
                    && tableConstraints.ForeignKeyConstraints.All(fk =>
                        !fk.SourceColumns.Any(c =>
                            c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)
                        )
                    )
                )
                {
                    var fkConstraintName = DbProviderUtils.GenerateForeignKeyConstraintName(
                        tableName,
                        column.ColumnName,
                        column.ReferencedTableName,
                        column.ReferencedColumnName
                    );
                    tableConstraints.ForeignKeyConstraints.Add(
                        new DmForeignKeyConstraint(
                            schemaName,
                            tableName,
                            NormalizeName(fkConstraintName),
                            [new DmOrderedColumn(column.ColumnName)],
                            column.ReferencedTableName,
                            [new DmOrderedColumn(column.ReferencedColumnName)],
                            column.OnDelete ?? DmForeignKeyAction.NoAction,
                            column.OnUpdate ?? DmForeignKeyAction.NoAction,
                            column.ReferencedSchemaName
                        )
                    );
                }
            }

            var columnDefinitionSql = SqlInlineColumnDefinition(table, column, tableConstraints, dbVersion);
            sql.Append(columnDefinitionSql);
        }

        if (tableConstraints.PrimaryKeyConstraint != null)
        {
            sql.AppendLine();
            sql.Append("  ,");
            sql.Append(SqlInlinePrimaryKeyTableConstraint(table, tableConstraints.PrimaryKeyConstraint));
        }

        foreach (var check in tableConstraints.CheckConstraints)
        {
            check.SchemaName = schemaName;
            check.TableName = tableName;

            sql.AppendLine();
            sql.Append("  ,");
            sql.Append(SqlInlineCheckTableConstraint(table, check));
        }

        // Default constraints are added inline with the column definition always during CREATE TABLE and ADD COLUMN
        // foreach (var def in tableConstraints.DefaultConstraints)
        // {
        //     def.SchemaName = schemaName;
        //     def.TableName = tableName;
        //
        //     sql.AppendLine();
        //     sql.Append("  ,");
        //     sql.Append(SqlInlineDefaultTableConstraint(table, def));
        // }

        foreach (var uc in tableConstraints.UniqueConstraints)
        {
            uc.SchemaName = schemaName;
            uc.TableName = tableName;

            sql.AppendLine();
            sql.Append("  ,");
            sql.Append(SqlInlineUniqueTableConstraint(table, uc, supportsOrderedKeysInConstraints));
        }

        // When creating a single table, we can add the foreign keys inline.
        // We assume that the referenced table already exists. These are the model's foreign keys and those its
        // columns declare that the provider cannot write inline (MySQL): rendering only the model's dropped the
        // latter, so [DmColumn(isForeignKey: true)] created no foreign key on MySQL or MariaDB.
        if (afterAllTablesConstraints == null && tableConstraints.ForeignKeyConstraints.Count > 0)
        {
            foreach (var fk in tableConstraints.ForeignKeyConstraints)
            {
                fk.SchemaName = schemaName;
                fk.TableName = tableName;

                sql.AppendLine();
                sql.Append("  ,");
                sql.Append(SqlInlineForeignKeyTableConstraint(table, fk));
            }
        }

        var createTableSqlStatement = SqlCreateTable(schemaName, tableName, sql.ToString());

        await ExecuteAsync(db, createTableSqlStatement, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // Add indexes AFTER the table is created
        foreach (var index in tableConstraints.Indexes)
        {
            index.SchemaName = schemaName;
            index.TableName = tableName;

            await CreateIndexIfNotExistsAsync(db, index, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var column in table.Columns.Where(c => c.IsAutoIncrement))
        {
            await CompleteAutoIncrementAsync(
                    db,
                    schemaName,
                    tableName,
                    await GetSupportedColumnAsync(db, column, tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        await CreateCommentsAsync(db, schemaName, tableName, table.Comment, table.Columns, tx, cancellationToken)
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <param name="primaryKey">The primary key constraint.</param>
    /// <param name="checkConstraints">The check constraints.</param>
    /// <param name="defaultConstraints">The default constraints.</param>
    /// <param name="uniqueConstraints">The unique constraints.</param>
    /// <param name="foreignKeyConstraints">The foreign key constraints.</param>
    /// <param name="indexes">The indexes.</param>
    /// <param name="comment">A text that the database keeps with the table. Null, the default, for none. SQLite ignores it.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "StyleCop.CSharp.OrderingRules",
        "SA1202:Elements should be ordered by access",
        Justification = "Reviewed."
    )]
    public virtual async Task<bool> CreateTableIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmColumn[] columns,
        DmPrimaryKeyConstraint? primaryKey = null,
        DmCheckConstraint[]? checkConstraints = null,
        DmDefaultConstraint[]? defaultConstraints = null,
        DmUniqueConstraint[]? uniqueConstraints = null,
        DmForeignKeyConstraint[]? foreignKeyConstraints = null,
        DmIndex[]? indexes = null,
        string? comment = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        if (columns == null || columns.Length == 0)
        {
            throw new ArgumentException("At least one column is required.", nameof(columns));
        }

        // Not with the constructor that takes the parts: it sets the names on them, and they can be parts of a shared model
        return await CreateTableIfNotExistsAsync(
                db,
                new DmTable
                {
                    SchemaName = schemaName,
                    TableName = tableName,
                    Columns = [.. columns],
                    PrimaryKeyConstraint = primaryKey,
                    CheckConstraints = [.. checkConstraints ?? []],
                    DefaultConstraints = [.. defaultConstraints ?? []],
                    UniqueConstraints = [.. uniqueConstraints ?? []],
                    ForeignKeyConstraints = [.. foreignKeyConstraints ?? []],
                    Indexes = [.. indexes ?? []],
                    Comment = comment,
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a table from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The table if found, otherwise null.</returns>
    public virtual async Task<DmTable?> GetTableAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrEmpty(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        // The name is a pattern here, in which an underscore stands for any character
        var tables = await GetTablesAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        return tables.Find(t => t.TableName == tableName)
            ?? tables.Find(t => t.TableName.Equals(tableName, StringComparison.OrdinalIgnoreCase))
            ?? tables.Find(t => t.TableName.Equals(NormalizeName(tableName), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gets the names of tables in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of table names.</returns>
    public virtual async Task<List<string>> GetTableNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetTableNames(schemaName, tableNameFilter);
        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets tables from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of tables.</returns>
    public abstract Task<List<DmTable>> GetTablesAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was dropped, otherwise false.</returns>
    public virtual async Task<bool> DropTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        // The name that DapperMatic writes, or else the table that is read is not the one that is dropped
        var table = await GetTableAsync(db, schemaName, NormalizeName(tableName), tx, cancellationToken)
            .ConfigureAwait(false);
        if (table is null || NormalizeName(table.TableName) != table.TableName)
        {
            return false;
        }

        schemaName = table.SchemaName;
        tableName = table.TableName;

        // drop all related objects
        // IMPORTANT: Drop foreign keys BEFORE indexes because MySQL creates implicit indexes for FKs
        foreach (var fk in table.ForeignKeyConstraints)
        {
            await DropForeignKeyConstraintIfExistsAsync(
                    db,
                    schemaName,
                    tableName,
                    fk.ConstraintName,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var index in table.Indexes)
        {
            await DropIndexIfExistsAsync(db, schemaName, tableName, index.IndexName, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var uc in table.UniqueConstraints)
        {
            await DropUniqueConstraintIfExistsAsync(db, schemaName, tableName, uc.ConstraintName, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var dc in table.DefaultConstraints)
        {
            await DropDefaultConstraintIfExistsAsync(
                    db,
                    schemaName,
                    tableName,
                    dc.ConstraintName,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        // USUALLY, this is done by the database provider, and
        // it's not necessary to do it here.
        // foreach (var cc in table.CheckConstraints)
        // {
        //     await DropCheckConstraintIfExistsAsync(
        //             db,
        //             schemaName,
        //             tableName,
        //             cc.ConstraintName,
        //             tx,
        //             cancellationToken
        //         )
        //         .ConfigureAwait(false);
        // }

        // USUALLY, this is done by the database provider, and
        // it's not necessary to do it here.
        // await DropPrimaryKeyConstraintIfExistsAsync(
        //         db,
        //         schemaName,
        //         tableName,
        //         tx,
        //         cancellationToken
        //     )
        //     .ConfigureAwait(false);

        var sql = SqlDropTable(schemaName, tableName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Renames a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="newTableName">The new table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was renamed, otherwise false.</returns>
    public virtual async Task<bool> RenameTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string newTableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        if (string.IsNullOrWhiteSpace(newTableName))
        {
            throw new ArgumentException("New table name is required.", nameof(newTableName));
        }

        RequireSupportedName("table", newTableName);

        if (!await DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var sql = SqlRenameTable(schemaName, tableName, newTableName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Truncates a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was truncated, otherwise false.</returns>
    public virtual async Task<bool> TruncateTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        if (!await DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var sql = SqlTruncateTable(schemaName, tableName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Gets the indexes from the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes.</returns>
    protected abstract Task<List<DmIndex>> GetIndexesInternalAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    private async Task CreateTablesAsync(
        IDbConnection db,
        DmTable[] tables,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var afterAllTablesConstraints = new List<DmTable>();
        var createdWithElements = new List<DmTable>();

        foreach (var table in tables)
        {
            if (
                HasOwnElements(table)
                && !await DoesTableExistAsync(db, table.SchemaName, table.TableName, tx, cancellationToken)
                    .ConfigureAwait(false)
            )
            {
                await ApplyElementsBeforeTableAsync(db, table, applyChanges: false, tx, cancellationToken)
                    .ConfigureAwait(false);
            }

            // CreateTableIfNotExistsAsync returns false if table already exists - that's OK, continue to next table
            var created = await CreateTableIfNotExistsAsync(db, table, afterAllTablesConstraints, tx, cancellationToken)
                .ConfigureAwait(false);
            if (created && HasOwnElements(table))
            {
                createdWithElements.Add(table);
            }
        }

        // Add foreign keys AFTER all tables are created
        foreach (var foreignKeyConstraint in afterAllTablesConstraints.SelectMany(x => x.ForeignKeyConstraints))
        {
            await CreateForeignKeyConstraintIfNotExistsAsync(
                    db,
                    foreignKeyConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        // A policy can query any of the tables
        foreach (var table in createdWithElements)
        {
            await ApplyProviderElementsAsync(
                    db,
                    table,
                    applyChanges: true,
                    applySharedChanges: false,
                    applyDrops: false,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }
    }
}
