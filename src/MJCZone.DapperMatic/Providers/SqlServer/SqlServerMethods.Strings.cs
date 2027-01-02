using System.Globalization;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;
using MJCZone.DapperMatic.Security;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    #region Schema Strings

    /// <inheritdoc/>
    protected override string SqlRenameSchema(string storedSchemaName, string newSchemaName) =>
        throw new NotSupportedException(
            $"SQL Server cannot rename the schema '{storedSchemaName}'. Create '{newSchemaName}', move each object to it with "
                + "ALTER SCHEMA ... TRANSFER, which removes the permissions on the object, and drop the old schema."
        );

    #endregion // Schema Strings

    #region Table Strings

    /// <summary>
    /// Generates the SQL to rename a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The current table name.</param>
    /// <param name="newTableName">The new table name.</param>
    /// <returns>The SQL string to rename the table.</returns>
    protected override string SqlRenameTable(string? schemaName, string tableName, string newTableName)
    {
        return $"EXEC sp_rename {ToTextLiteral(GetSchemaQualifiedIdentifierName(schemaName, tableName))}, {ToTextLiteral(NormalizeName(newTableName))}";
    }

    /// <summary>
    /// Generates an SQL statement to rename a column, an index or a constraint.
    /// </summary>
    /// <param name="objectName">The current name, quoted and qualified: a column and an index are named by their table.</param>
    /// <param name="newName">The new name, not quoted.</param>
    /// <param name="objectType">The kind of object, such as COLUMN, INDEX or OBJECT.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlRename(string objectName, string newName, string objectType)
    {
        return (
            "sp_rename @objname, @newname, @objtype",
            new
            {
                objname = objectName,
                newname = newName,
                objtype = objectType,
            }
        );
    }

    /// <summary>
    /// Generates an SQL statement that tells whether SQL Server keeps the history of a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlIsTemporalTable(string? schemaName, string tableName)
    {
        return (
            "SELECT CASE WHEN OBJECTPROPERTY(OBJECT_ID(@table), 'TableTemporalType') = 2 THEN 1 ELSE 0 END",
            new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName) }
        );
    }

    /// <summary>
    /// Generates an SQL statement to stop keeping the history of a table. The history so far stays.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlTurnOffVersioning(string? schemaName, string tableName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} SET (SYSTEM_VERSIONING = OFF)";
    }

    #endregion // Table Strings

    #region Column Strings

    /// <summary>
    /// Generates an SQL statement to change the data type and nullability of a column.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="sqlType">The new data type.</param>
    /// <param name="collation">The collation to keep, or null for a type that has none.</param>
    /// <param name="isNullable">Whether the column allows nulls.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlAlterColumn(
        string? schemaName,
        string tableName,
        string columnName,
        string sqlType,
        string? collation,
        bool isNullable
    )
    {
        var collate = collation is null ? string.Empty : $" {SqlCollate(collation)}";
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} ALTER COLUMN {GetQuotedIdentifier(columnName)} {sqlType}{collate} {(isNullable ? "NULL" : "NOT NULL")}";
    }

    /// <inheritdoc/>
    /// <remarks>
    /// SQL Server calls it a computed column. It accepts no type for one, and NOT NULL only when its values are stored.
    /// </remarks>
    protected override string SqlInlineGeneratedColumn(DmColumn column, Version dbVersion)
    {
        ArgumentNullException.ThrowIfNull(column);
        var nullable = column.IsNullable ? string.Empty : " NOT NULL";
        return $"{QuoteName(column.ColumnName)} {SqlGeneratedClause(column)}{(column.IsStored ? nullable : string.Empty)}";
    }

    /// <inheritdoc/>
    protected override string SqlGeneratedClause(DmColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        var expression = column.GetGeneratedExpression(ProviderType)!;
        ValidateExpression(expression);
        return $"AS ({expression}){(column.IsStored ? " PERSISTED" : string.Empty)}";
    }

    /// <summary>
    /// Generates SQL that drops the temporary tables that rewrite expressions, which stay behind when SQL Server refuses one.
    /// It is a statement of its own, because SQL Server reads the rest of a batch with the columns of the old table.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropComparisonTables() =>
        "DROP TABLE IF EXISTS #dm_column_comparison, #dm_index_comparison";

    /// <summary>
    /// Generates SQL that returns the expression of a computed column in the way that SQL Server stores it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNames">The columns that the expression uses.</param>
    /// <param name="expression">The expression.</param>
    /// <returns>The SQL statements.</returns>
    protected virtual string SqlRewriteGeneratedExpression(
        string? schemaName,
        string tableName,
        IReadOnlyList<string> columnNames,
        string expression
    )
    {
        ValidateExpression(expression);
        return $"""
            SELECT TOP (0) {string.Join(", ", columnNames.Select(QuoteStoredName).Prepend("1 AS dm_key"))}
                INTO #dm_column_comparison
                FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)};
            ALTER TABLE #dm_column_comparison ADD dm_generated AS ({expression});
            SELECT definition FROM tempdb.sys.computed_columns
                WHERE object_id = OBJECT_ID('tempdb..#dm_column_comparison') AND name = 'dm_generated';
            DROP TABLE #dm_column_comparison;
            """;
    }

    /// <summary>
    /// Generates an SQL query that finds the columns of a table that a foreign key references.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL query and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetReferencedColumns(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT DISTINCT COL_NAME(referenced_object_id, referenced_column_id)
            FROM sys.foreign_key_columns
            WHERE referenced_object_id = OBJECT_ID(@table)
            """;

        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName) });
    }

    /// <summary>
    /// Generates SQL that finds what a column has that DapperMatic does not read.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="isDropped">Whether the column itself is dropped too, and not only the constraints that use it.</param>
    /// <returns>The SQL query and its parameters. Each row describes one thing.</returns>
    protected virtual (string sql, object parameters) SqlGetOtherColumnFeatures(
        string? schemaName,
        string tableName,
        string columnName,
        bool isDropped
    )
    {
        const string sql = """
            SELECT 'permissions on only this column'
            FROM sys.columns c
            WHERE @isDropped = 1 AND c.object_id = OBJECT_ID(@table) AND c.name = @columnName AND EXISTS (
                SELECT 1 FROM sys.database_permissions p
                WHERE p.class = 1 AND p.major_id = c.object_id AND p.minor_id = c.column_id
            )
            UNION ALL
            SELECT 'extended property ' + p.name
            FROM sys.columns c
                JOIN sys.extended_properties p ON p.class = 1 AND p.major_id = c.object_id AND p.minor_id = c.column_id
            WHERE @isDropped = 1 AND c.object_id = OBJECT_ID(@table) AND c.name = @columnName AND p.name <> 'MS_Description'
            UNION ALL
            SELECT 'check constraint ' + name + ', which is disabled or not trusted'
            FROM sys.check_constraints
            WHERE parent_object_id = OBJECT_ID(@table) AND is_not_trusted = 1
                AND CHARINDEX(QUOTENAME(@columnName), definition) > 0
            UNION ALL
            SELECT 'foreign key ' + f.name + ', which is disabled or not trusted'
            FROM sys.foreign_keys f
                JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id
            WHERE f.parent_object_id = OBJECT_ID(@table) AND f.is_not_trusted = 1
                AND COL_NAME(fc.parent_object_id, fc.parent_column_id) = @columnName
            UNION ALL
            SELECT 'unique constraint ' + i.name + ', which is clustered or has options'
            FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                JOIN sys.data_spaces s ON s.data_space_id = i.data_space_id
            WHERE i.object_id = OBJECT_ID(@table) AND i.is_unique_constraint = 1
                AND COL_NAME(ic.object_id, ic.column_id) = @columnName
                AND (i.type = 1 OR i.fill_factor <> 0 OR i.is_padded = 1 OR i.ignore_dup_key = 1 OR i.allow_row_locks = 0
                    OR i.allow_page_locks = 0 OR s.is_default = 0
                    OR EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = i.object_id AND p.index_id = i.index_id
                        AND p.data_compression <> 0))
            """;

        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName), columnName, isDropped });
    }

    /// <inheritdoc/>
    /// <remarks>SQL Server has different procedures to add, change and remove a property, so an old one is removed first.</remarks>
    protected override (string sql, object? parameters) SqlSetComment(
        string? schemaName,
        string tableName,
        string? columnName,
        string? comment
    )
    {
        const string sql = $"""
            IF EXISTS (
                SELECT 1 FROM sys.extended_properties p
                    LEFT JOIN sys.columns c ON c.object_id = p.major_id AND c.column_id = p.minor_id
                WHERE p.class = 1 AND p.major_id = OBJECT_ID(@table) AND p.name = '{CommentProperty}'
                    AND ((@columnName IS NULL AND p.minor_id = 0) OR c.name = @columnName)
            )
                EXEC sys.sp_dropextendedproperty @name = N'{CommentProperty}', @level0type = N'SCHEMA', @level0name = @schemaName,
                    @level1type = N'TABLE', @level1name = @tableName, @level2type = @columnType, @level2name = @columnName;
            IF @comment IS NOT NULL
                EXEC sys.sp_addextendedproperty @name = N'{CommentProperty}', @value = @comment, @level0type = N'SCHEMA',
                    @level0name = @schemaName, @level1type = N'TABLE', @level1name = @tableName, @level2type = @columnType,
                    @level2name = @columnName;
            """;

        return (
            sql,
            new
            {
                table = GetSchemaQualifiedIdentifierName(schemaName, tableName),
                schemaName = string.IsNullOrWhiteSpace(schemaName) ? DefaultSchema : schemaName,
                tableName,
                columnType = columnName is null ? null : "COLUMN",
                columnName,
                comment,
            }
        );
    }

    #endregion // Column Strings

    #region Check Constraint Strings

    /// <summary>
    /// Generates an SQL statement to get the check constraints that use a column, and their state.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetCheckConstraintsOfColumn(
        string? schemaName,
        string tableName,
        string columnName
    )
    {
        const string sql = """
            SELECT cc.name, cc.definition, cc.is_disabled, cc.is_not_trusted, cc.is_not_for_replication
            FROM sys.check_constraints cc
            WHERE cc.parent_object_id = OBJECT_ID(@table) AND CHARINDEX(QUOTENAME(@column), cc.definition) > 0
            """;

        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName), column = columnName });
    }

    /// <summary>
    /// Generates an SQL statement to add back a check constraint that was read from the database.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint, exactly as the database has it.</param>
    /// <param name="definition">The condition in parentheses, as the database wrote it.</param>
    /// <param name="isDisabled">Whether the constraint is turned off.</param>
    /// <param name="isNotTrusted">Whether existing rows were not checked.</param>
    /// <param name="isNotForReplication">Whether replication is exempt.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlRestoreCheckConstraint(
        string? schemaName,
        string tableName,
        string constraintName,
        string definition,
        bool isDisabled,
        bool isNotTrusted,
        bool isNotForReplication
    )
    {
        var alterTable = $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)}";
        var name = GetQuotedIdentifier(constraintName);
        var check = isNotForReplication ? "CHECK NOT FOR REPLICATION" : "CHECK";
        var sql =
            $"{alterTable} WITH {(isNotTrusted ? "NOCHECK" : "CHECK")} ADD CONSTRAINT {name} {check} {definition}";
        return isDisabled ? $"{sql}; {alterTable} NOCHECK CONSTRAINT {name}" : sql;
    }

    /// <summary>
    /// Generates an SQL statement to drop a check constraint that was read from the database.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint, exactly as the database has it.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropStoredCheckConstraint(string? schemaName, string tableName, string constraintName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} DROP CONSTRAINT {GetQuotedIdentifier(constraintName)}";
    }

    #endregion // Check Constraint Strings

    #region Default Constraint Strings
    #endregion // Default Constraint Strings

    #region Primary Key Strings
    #endregion // Primary Key Strings

    #region Unique Constraint Strings
    #endregion // Unique Constraint Strings

    #region Foreign Key Constraint Strings
    #endregion // Foreign Key Constraint Strings

    #region Index Strings

    /// <summary>
    /// Generates SQL that returns 1 if some rows have the same values in the keys of an index, and 0 otherwise.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <param name="columnName">The name of a column that gets another collation, or null.</param>
    /// <param name="collation">That collation.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlHasDuplicates(DmIndex index, string? columnName = null, string? collation = null)
    {
        var where = string.Empty;
        if (index.Condition is not null)
        {
            ValidateCondition(index.Condition);
            where = $" WHERE {index.Condition}";
        }

        var keys = index.Columns.Select(c =>
            collation is not null && c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
                ? $"{QuoteName(c.ColumnName)} {SqlCollate(collation)}"
                : QuoteName(c.ColumnName)
        );
        return $"SELECT CASE WHEN EXISTS (SELECT 1 FROM {GetSchemaQualifiedIdentifierName(index.SchemaName, index.TableName)}{where}"
            + $" GROUP BY {string.Join(", ", keys)} HAVING COUNT(*) > 1)"
            + " THEN 1 ELSE 0 END";
    }

    /// <summary>
    /// Generates an SQL statement to replace an index.
    /// </summary>
    /// <param name="index">The new index, which has the name of the old one.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlReplaceIndex(DmIndex index) => SqlCreateIndex(index, "DROP_EXISTING = ON");

    /// <inheritdoc/>
    protected override string SqlCreateIndex(DmIndex index) => SqlCreateIndex(index, null);

    /// <summary>
    /// Generates an SQL statement to create an index.
    /// </summary>
    /// <param name="index">The index, which has only what the database supports.</param>
    /// <param name="option">One more option for the statement, such as the one that replaces an index.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCreateIndex(DmIndex index, string? option)
    {
        ArgumentNullException.ThrowIfNull(index);
        var own = index as DmSqlServerIndex ?? new DmSqlServerIndex(index.IndexName, []);
        ValidateIndexFeatures(index);

        // A clustered columnstore index has every column, so it names only the ones that it is ordered by
        var hasEveryColumn = own is { IsClustered: true, IsColumnstore: true };
        var definition =
            !hasEveryColumn ? $" {SqlIndexDefinition(index)}"
            : index.Columns.Count > 0 ? $" ORDER ({string.Join(", ", index.Columns.Select(c => QuoteName(c.ColumnName)))})"
            : string.Empty;
        List<string?> options =
        [
            own.FillFactor is 0 or 100 ? null : string.Create(CultureInfo.InvariantCulture, $"FILLFACTOR = {own.FillFactor}"),
            own.Compression switch
            {
                DmSqlServerCompression.Row => "DATA_COMPRESSION = ROW",
                DmSqlServerCompression.Page => "DATA_COMPRESSION = PAGE",
                DmSqlServerCompression.ColumnstoreArchive => "DATA_COMPRESSION = COLUMNSTORE_ARCHIVE",
                _ => null,
            },
            own.IgnoreDuplicateKeys ? "IGNORE_DUP_KEY = ON" : null,
            option,
        ];
        options.RemoveAll(o => o is null);

        return $"CREATE {(index.IsUnique ? "UNIQUE " : string.Empty)}{(own.IsClustered ? "CLUSTERED " : string.Empty)}"
            + $"{(own.IsColumnstore ? "COLUMNSTORE " : string.Empty)}INDEX {QuoteName(index.IndexName)}"
            + $" ON {GetSchemaQualifiedIdentifierName(index.SchemaName, index.TableName)}{definition}"
            + (options.Count == 0 ? string.Empty : $" WITH ({string.Join(", ", options)})");
    }

    /// <summary>
    /// Generates the words that make a constraint a primary key. It is nonclustered when an index of the table is clustered,
    /// because a table can have only one.
    /// </summary>
    /// <param name="table">The table, with its indexes.</param>
    /// <returns>The part of the statement.</returns>
    protected override string SqlPrimaryKey(DmTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return HasNonclusteredPrimaryKey(table)
            ? "PRIMARY KEY NONCLUSTERED"
            : base.SqlPrimaryKey(table);
    }

    /// <summary>
    /// Generates SQL that returns the name of the clustered index of a table, which can be its primary key.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetClusteredIndexName(string? schemaName, string tableName) =>
        (
            "SELECT name FROM sys.indexes WHERE object_id = OBJECT_ID(@TableName) AND type IN (1, 5)",
            new { TableName = GetSchemaQualifiedIdentifierName(schemaName, tableName) }
        );

    /// <summary>
    /// Generates SQL that finds the tables of a schema with something that only SQL Server has.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">A table, or null for every table.</param>
    /// <returns>The SQL query and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetTablesWithElements(string? schemaName, string? tableName = null)
    {
        const string sql = """
            SELECT
                t.name AS table_name,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM sys.security_predicates p WHERE p.target_object_id = t.object_id
                ) THEN 1 ELSE 0 END AS bit) AS has_policies,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM sys.database_permissions p WHERE p.class = 1 AND p.major_id = t.object_id AND p.minor_id = 0
                ) THEN 1 ELSE 0 END AS bit) AS has_grants,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM sys.indexes i WHERE i.object_id = t.object_id AND i.is_primary_key = 1 AND i.type = 2
                ) AND NOT EXISTS (
                    -- With another clustered index, the key cannot be clustered
                    SELECT 1 FROM sys.indexes i WHERE i.object_id = t.object_id AND i.type IN (1, 5)
                ) THEN 1 ELSE 0 END AS bit) AS has_nonclustered_key,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM sys.indexes i WHERE i.object_id = t.object_id AND i.is_primary_key = 1 AND i.type = 1
                ) THEN 1 ELSE 0 END AS bit) AS has_clustered_key
            FROM sys.tables t
            WHERE SCHEMA_NAME(t.schema_id) = @schemaName AND (@tableName IS NULL OR t.name = @tableName)
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), tableName });
    }

    /// <summary>
    /// Generates SQL that returns the condition of an index as SQL Server stores it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNames">The columns in the condition, exactly as they are stored.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>The SQL statements.</returns>
    protected virtual string SqlRewriteIndexCondition(
        string? schemaName,
        string tableName,
        IReadOnlyList<string> columnNames,
        string condition
    )
    {
        ValidateCondition(condition);

        // The key is a column of its own, because SQL Server does not accept every type as a key
        return $"""
            SELECT TOP (0) {string.Join(", ", columnNames.Select(QuoteStoredName).Prepend("1 AS dm_key"))}
                INTO #dm_index_comparison
                FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)};
            CREATE INDEX dm_index ON #dm_index_comparison (dm_key) WHERE {condition};
            SELECT filter_definition FROM tempdb.sys.indexes
                WHERE object_id = OBJECT_ID('tempdb..#dm_index_comparison') AND name = 'dm_index';
            DROP TABLE #dm_index_comparison;
            """;
    }
    #endregion // Index Strings

    #region View Strings

    /// <inheritdoc/>
    /// <remarks>The view keeps its permissions.</remarks>
    protected override IReadOnlyList<string> SqlUpdateView(string? schemaName, string viewName, string definition)
    {
        SqlExpressionValidator.ValidateViewDefinition(definition, nameof(definition));
        return
        [
            $"ALTER VIEW {GetSchemaQualifiedIdentifierName(schemaName, viewName)} AS {ReplaceSchemaPlaceholder(schemaName, definition)}",
        ];
    }

    /// <summary>
    /// Generates the SQL to get view names.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewNameFilter">The view name filter.</param>
    /// <returns>A tuple containing the SQL string and parameters.</returns>
    protected override (string sql, object parameters) SqlGetViewNames(
        string? schemaName,
        string? viewNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""

                        SELECT
                            v.[name] AS ViewName
                        FROM sys.objects v
                            INNER JOIN sys.sql_modules m ON v.object_id = m.object_id
                        WHERE
                            v.[type] = 'V'
                            AND v.is_ms_shipped = 0
                            AND SCHEMA_NAME(v.schema_id) = @schemaName
                            {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND v.[name] LIKE @where ESCAPE '!'"
            )}
                        ORDER BY
                            SCHEMA_NAME(v.schema_id),
                            v.[name]
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Generates the SQL to get views.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewNameFilter">The view name filter.</param>
    /// <returns>A tuple containing the SQL string and parameters.</returns>
    protected override (string sql, object parameters) SqlGetViews(string? schemaName, string? viewNameFilter)
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""

                        SELECT
                            SCHEMA_NAME(v.schema_id) AS SchemaName,
                            v.[name] AS ViewName,
                            m.definition AS Definition
                        FROM sys.objects v
                            INNER JOIN sys.sql_modules m ON v.object_id = m.object_id
                        WHERE
                            v.[type] = 'V'
                            AND v.is_ms_shipped = 0
                            AND SCHEMA_NAME(v.schema_id) = @schemaName
                            {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND v.[name] LIKE @where ESCAPE '!'"
            )}
                        ORDER BY
                            SCHEMA_NAME(v.schema_id),
                            v.[name]
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

#pragma warning disable SA1201 // Elements should appear in the correct order
    private static readonly char[] WhiteSpaceCharacters = [' ', '\t', '\n', '\r'];
#pragma warning restore SA1201 // Elements should appear in the correct order

    /// <summary>
    /// Normalizes the view definition by stripping off the CREATE VIEW statement.
    /// </summary>
    /// <param name="definition">The view definition.</param>
    /// <returns>The normalized view definition.</returns>
    /// <exception cref="Exception">Thrown when the view definition cannot be parsed.</exception>
    protected override string NormalizeViewDefinition(string definition)
    {
        definition = definition.Trim();

        // strip off the CREATE VIEW statement ending with the AS
        var indexOfAs = -1;
        for (var i = 0; i < definition.Length; i++)
        {
            if (i == 0)
            {
                continue;
            }

            if (i == definition.Length - 2)
            {
                break;
            }

            if (
                !WhiteSpaceCharacters.Contains(definition[i - 1])
                || char.ToUpperInvariant(definition[i]) != 'A'
                || char.ToUpperInvariant(definition[i + 1]) != 'S'
                || !WhiteSpaceCharacters.Contains(definition[i + 2])
            )
            {
                continue;
            }

            indexOfAs = i;
            break;
        }
        if (indexOfAs == -1)
        {
            // throw an exception if the view definition cannot be parsed
            throw new InvalidDataException("Could not parse view definition: " + definition);
        }

        return definition[(indexOfAs + 3)..].Trim();
    }
    #endregion // View Strings

    #region Sequence Strings

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetSequences(string? schemaName, string? sequenceNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(sequenceNameFilter) ? null : ToLikeString(sequenceNameFilter);
        var sql = $"""
            SELECT
                s.name AS schema_name,
                q.name AS sequence_name,
                TYPE_NAME(q.system_type_id) AS sql_type,
                TRY_CAST(CAST(q.start_value AS nvarchar(60)) AS bigint) AS start_value,
                CAST(CAST(q.increment AS nvarchar(60)) AS bigint) AS increment_by,
                TRY_CAST(CAST(q.minimum_value AS nvarchar(60)) AS bigint) AS min_value,
                TRY_CAST(CAST(q.maximum_value AS nvarchar(60)) AS bigint) AS max_value,
                CASE WHEN q.is_cached = 0 THEN 0 ELSE NULLIF(q.cache_size, 0) END AS cache_size,
                q.is_cycling
            FROM sys.sequences q
                INNER JOIN sys.schemas s ON s.schema_id = q.schema_id
            WHERE s.name = @schemaName
                {(where is null ? string.Empty : "AND q.name LIKE @where ESCAPE '!'")}
            ORDER BY q.name
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <inheritdoc/>
    protected override string SqlAlterSequence(DmSequence stored, DmSequence sequence) =>
        SqlSequenceType(stored.DotnetType) == SqlSequenceType(sequence.DotnetType)
            ? base.SqlAlterSequence(stored, sequence)
            : throw new ChangeRefusedException(
                $"SQL Server cannot change the type of sequence '{stored.SequenceName}' from {SqlSequenceType(stored.DotnetType)}"
                    + $" to {SqlSequenceType(sequence.DotnetType)}"
            );

    /// <inheritdoc/>
    protected override string SqlRenameSequence(string? schemaName, string sequenceName, string newSequenceName) =>
        $"EXEC sp_rename {ToTextLiteral(GetSchemaQualifiedIdentifierName(schemaName, sequenceName))},"
        + $" {ToTextLiteral(NormalizeName(newSequenceName))}, 'OBJECT'";

    /// <inheritdoc/>
    protected override string? SqlSequenceType(Type type) =>
        type == typeof(byte) ? "tinyint"
        : type == typeof(decimal) ? "decimal(18,0)"
        : base.SqlSequenceType(type);

    #endregion // Sequence Strings

    #region Function Strings

    /// <summary>
    /// Creates SQL that gets the functions of a schema.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="functionNameFilter">Optional filter for function names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetFunctions(string? schemaName, string? functionNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(functionNameFilter) ? null : ToLikeString(functionNameFilter);
        var sql = $"""
            SELECT
                s.name AS SchemaName,
                o.name AS FunctionName,
                m.definition AS Definition,
                m.is_schema_bound AS IsSchemaBound,
                m.null_on_null_input AS ReturnsNullOnNullInput,
                m.uses_native_compilation AS IsNativelyCompiled,
                CASE m.execute_as_principal_id
                    WHEN -2 THEN 'OWNER'
                    ELSE USER_NAME(m.execute_as_principal_id)
                END AS ExecuteAs
            FROM sys.objects o
                INNER JOIN sys.schemas s ON s.schema_id = o.schema_id
                INNER JOIN sys.sql_modules m ON m.object_id = o.object_id
            WHERE o.type IN ('FN', 'IF', 'TF') AND o.is_ms_shipped = 0 AND s.name = @schemaName
                {(where is null ? string.Empty : "AND o.name LIKE @where ESCAPE '!'")}
            ORDER BY o.name
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <inheritdoc/>
    protected override string SqlCreateFunction(DmProviderFunction function) =>
        SqlWriteFunction("CREATE", (DmSqlServerFunction)function);

    /// <summary>
    /// Creates SQL that creates or alters a function.
    /// </summary>
    /// <param name="verb"><c>CREATE</c> or <c>ALTER</c>.</param>
    /// <param name="function">The function.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlWriteFunction(string verb, DmSqlServerFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var schemaName = function.SchemaName;
        List<string> options = [];
        if (function.IsSchemaBound)
        {
            options.Add("SCHEMABINDING");
        }

        if (function.ReturnsNullOnNullInput)
        {
            options.Add("RETURNS NULL ON NULL INPUT");
        }

        if (function.ExecuteAs is { } user)
        {
            options.Add(
                user.Equals("OWNER", StringComparison.OrdinalIgnoreCase)
                    ? "EXECUTE AS OWNER"
                    : $"EXECUTE AS N'{user.Replace("'", "''", StringComparison.Ordinal)}'"
            );
        }

        var body = ReplaceSchemaPlaceholder(schemaName, function.Body!);
        return $"{verb} FUNCTION {GetSchemaQualifiedIdentifierName(schemaName, function.FunctionName)}"
            + $"({EndComment(ReplaceSchemaPlaceholder(schemaName, function.Parameters ?? string.Empty))})"
            + $" RETURNS {EndComment(ReplaceSchemaPlaceholder(schemaName, function.Returns))}"
            + (options.Count == 0 ? string.Empty : $" WITH {string.Join(", ", options)}")
            + (function.ResultKind == "query" ? $" AS\nRETURN (\n{body}\n)" : $" AS\nBEGIN\n{body}\nEND");
    }

    /// <inheritdoc/>
    /// <remarks><c>sp_rename</c> leaves the old name in the text of the function, so the text is written again.</remarks>
    protected override IReadOnlyList<string> SqlRenameFunction(DmProviderFunction stored, string newFunctionName)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (stored.OtherFeatures is { } features)
        {
            throw new ChangeRefusedException(
                $"Function '{stored.FunctionName}' cannot be renamed, because that would lose {features}."
            );
        }

        var name = NormalizeName(newFunctionName);
        return
        [
            $"EXEC sp_rename {ToTextLiteral(QualifyFunction(stored))}, {ToTextLiteral(name)}, 'OBJECT'",
            SqlWriteFunction("ALTER", (DmSqlServerFunction)stored.WithName(stored.SchemaName, name)),
        ];
    }

    #endregion // Function Strings

    #region Policy Strings

    /// <summary>
    /// Creates SQL that lists the policies of a table, with one row for each predicate.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="policyNameFilter">Optional filter for policy names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetPolicies(
        string? schemaName,
        string tableName,
        string? policyNameFilter = null
    )
    {
        // A predicate is stored as ([schema].[function]([column],[column]))
        var where = string.IsNullOrWhiteSpace(policyNameFilter) ? null : ToLikeString(policyNameFilter);
        var sql = $"""
            SELECT
                sp.object_id AS PolicyId,
                SCHEMA_NAME(sp.schema_id) AS PolicySchema,
                sp.name AS PolicyName,
                sp.is_enabled AS IsEnabled,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM sys.security_predicates o
                    WHERE o.object_id = sp.object_id AND o.target_object_id <> p.target_object_id
                ) THEN 1 ELSE 0 END AS bit) AS CoversOtherTables,
                p.predicate_type_desc + COALESCE(' ' + p.operation_desc, '') COLLATE DATABASE_DEFAULT AS Kind,
                p.predicate_definition AS PredicateDefinition,
                f.object_id AS FunctionId,
                SCHEMA_NAME(f.schema_id) AS FunctionSchema,
                f.name AS FunctionName,
                m.definition AS FunctionText
            FROM sys.security_policies sp
                INNER JOIN sys.security_predicates p ON p.object_id = sp.object_id
                LEFT JOIN sys.objects f
                    ON f.object_id = OBJECT_ID(SUBSTRING(p.predicate_definition, 2, CHARINDEX('(', p.predicate_definition, 2) - 2))
                LEFT JOIN sys.sql_modules m ON m.object_id = f.object_id
            WHERE p.target_object_id = OBJECT_ID(@table)
                {(where is null ? string.Empty : "AND sp.name LIKE @where ESCAPE '!'")}
            ORDER BY sp.name, p.security_predicate_id
            """;
        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName), where });
    }

    /// <summary>
    /// Creates SQL that lists the functions that are named after policies.
    /// </summary>
    /// <param name="policyIds">The object IDs of the policies.</param>
    /// <param name="suffixes">What follows the name of the policy in the name of a function.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetPolicyFunctions(
        IEnumerable<int> policyIds,
        IEnumerable<string> suffixes
    )
    {
        const string sql = """
            SELECT sp.object_id AS policy_id, f.object_id, SCHEMA_NAME(f.schema_id) AS function_schema, f.name, m.definition
            FROM sys.security_policies sp
                INNER JOIN sys.objects f ON f.schema_id = sp.schema_id AND f.type = 'IF'
                INNER JOIN sys.sql_modules m ON m.object_id = f.object_id
            WHERE sp.object_id IN @policyIds AND f.name LIKE REPLACE(sp.name, '_', '[_]') + '[_]%'
                AND STUFF(f.name, 1, LEN(sp.name), '') IN @suffixes AND m.definition IS NOT NULL
            """;
        return (sql, new { policyIds, suffixes });
    }

    /// <summary>
    /// Creates SQL that lists the columns of a table with the type and, when it is not that of the database, the collation
    /// that a function needs to take their values.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetPolicyColumns(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT
                c.name AS column_name,
                COALESCE(c.system_type_name, c.user_type_name) AS sql_type,
                CASE
                    WHEN c.collation_name <> CONVERT(sysname, DATABASEPROPERTYEX(DB_NAME(), 'Collation')) THEN c.collation_name
                END AS collation
            FROM sys.dm_exec_describe_first_result_set(@query, NULL, 0) c
            WHERE c.name IS NOT NULL AND COALESCE(c.system_type_name, c.user_type_name) IS NOT NULL
            ORDER BY c.column_ordinal
            """;
        return (sql, new { query = $"SELECT * FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)}" });
    }

    /// <summary>
    /// Creates SQL to create the function of a condition. The condition reads the columns from a one-row table with the name
    /// of the real one, so it is written as it would be in a query.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="conditionTableName">The name that the condition can use for the table.</param>
    /// <param name="condition">The condition.</param>
    /// <param name="columns">The columns that the condition names.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreatePolicyFunction(
        string? schemaName,
        string functionName,
        string conditionTableName,
        string condition,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    )
    {
        ArgumentNullException.ThrowIfNull(columns);
        ValidateCondition(condition);
        var parameters = columns.Select((c, i) => $"{GetParameterName(c.Name, i)} {c.SqlType}");
        var values = columns.Select(
            (c, i) =>
                GetParameterName(c.Name, i)
                + (c.Collation is null ? string.Empty : $" COLLATE {c.Collation}")
                + $" AS {QuoteStoredName(c.Name)}"
        );
        var from =
            columns.Count == 0
                ? string.Empty
                : $" FROM (SELECT {string.Join(", ", values)}) AS {QuoteName(conditionTableName)}";
        return $"CREATE FUNCTION {GetSchemaQualifiedIdentifierName(schemaName, functionName)}({string.Join(", ", parameters)})\n"
            + "RETURNS TABLE WITH SCHEMABINDING AS RETURN\n"
            + $"SELECT 1 AS allowed{from}\n"
            + $"WHERE ({condition.Replace("{schema}", QuoteName(NormalizeSchemaName(schemaName) ?? DefaultSchema), StringComparison.Ordinal)})";
    }

    /// <summary>
    /// Creates the call of a policy function in a predicate.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="columns">The columns that the function takes.</param>
    /// <returns>SQL expression.</returns>
    protected virtual string SqlCallPolicyFunction(
        string? schemaName,
        string functionName,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    ) =>
        $"{GetSchemaQualifiedIdentifierName(schemaName, functionName)}({string.Join(",", columns.Select(c => QuoteStoredName(c.Name)))})";

    /// <summary>
    /// Creates SQL to create a policy.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="predicates">The kind of each predicate, and the call of its function.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreatePolicy(
        string? schemaName,
        string tableName,
        DmSqlServerPolicy policy,
        IEnumerable<(string Kind, string Call)> predicates
    )
    {
        RequireSupportedName("policy", policy.Name, tableName);

        // A kind is written as "BLOCK PREDICATE ... AFTER INSERT"
        var table = GetSchemaQualifiedIdentifierName(schemaName, tableName);
        var adds = predicates.Select(p =>
        {
            var words = p.Kind.Split(' ', 2);
            return $"ADD {words[0]} PREDICATE {p.Call} ON {table}" + (words.Length > 1 ? $" {words[1]}" : string.Empty);
        });
        return $"CREATE SECURITY POLICY {GetSchemaQualifiedIdentifierName(schemaName, policy.Name)} {string.Join(", ", adds)}"
            + $" WITH (STATE = {(policy.IsEnabled ? "ON" : "OFF")}, SCHEMABINDING = ON)";
    }

    /// <summary>
    /// Creates SQL to turn a policy on or off.
    /// </summary>
    /// <param name="storedSchemaName">The schema of the policy.</param>
    /// <param name="storedPolicyName">The name of the policy, as it is stored.</param>
    /// <param name="isEnabled">Whether SQL Server applies it.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlSetPolicyEnabled(string storedSchemaName, string storedPolicyName, bool isEnabled) =>
        $"ALTER SECURITY POLICY {QuoteStoredName(storedSchemaName)}.{QuoteStoredName(storedPolicyName)}"
        + $" WITH (STATE = {(isEnabled ? "ON" : "OFF")})";

    /// <summary>
    /// Creates SQL to rename a policy.
    /// </summary>
    /// <param name="storedSchemaName">The schema of the policy.</param>
    /// <param name="storedPolicyName">The name of the policy, as it is stored.</param>
    /// <param name="newPolicyName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenamePolicy(string storedSchemaName, string storedPolicyName, string newPolicyName)
    {
        var name = $"{QuoteStoredName(storedSchemaName)}.{QuoteStoredName(storedPolicyName)}";
        return $"EXEC sp_rename {ToTextLiteral(name)}, {ToTextLiteral(NormalizeName(newPolicyName))}, N'OBJECT'";
    }

    /// <summary>
    /// Creates SQL to drop a policy.
    /// </summary>
    /// <param name="storedSchemaName">The schema of the policy.</param>
    /// <param name="storedPolicyName">The name of the policy, as it is stored.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropPolicy(string storedSchemaName, string storedPolicyName) =>
        $"DROP SECURITY POLICY {QuoteStoredName(storedSchemaName)}.{QuoteStoredName(storedPolicyName)}";

    /// <summary>
    /// Creates SQL to drop a policy function.
    /// </summary>
    /// <param name="storedSchemaName">The schema of the function.</param>
    /// <param name="storedFunctionName">The name of the function, as it is stored.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropPolicyFunction(string storedSchemaName, string storedFunctionName) =>
        $"DROP FUNCTION {QuoteStoredName(storedSchemaName)}.{QuoteStoredName(storedFunctionName)}";

    #endregion // Policy Strings

    #region Grant Strings

    /// <summary>
    /// Creates SQL that lists the permissions given or denied on a table.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetPermissions(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT r.name AS role_name, p.permission_name, CAST(CASE WHEN p.state = 'D' THEN 1 ELSE 0 END AS bit) AS is_denied
            FROM sys.database_permissions p
                INNER JOIN sys.database_principals r ON r.principal_id = p.grantee_principal_id
            WHERE p.class = 1 AND p.major_id = OBJECT_ID(@table) AND p.minor_id = 0
            ORDER BY r.name, p.permission_name
            """;
        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName) });
    }

    /// <summary>
    /// Creates SQL to give a role permissions on a table, deny them, or take either away.
    /// </summary>
    /// <param name="command">GRANT, DENY or REVOKE.</param>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="role">The role or user.</param>
    /// <param name="privileges">The permissions.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlChangePermissions(
        string command,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges
    ) =>
        $"{command} {string.Join(", ", GetPrivilegeNames(privileges))}"
        + $" ON OBJECT::{GetSchemaQualifiedIdentifierName(schemaName, tableName)}"
        + $" {(command == "REVOKE" ? "FROM" : "TO")} {QuoteStoredName(role)}";

    #endregion // Grant Strings

    #region Role Strings

    /// <summary>
    /// Creates SQL that lists the roles of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="roleNameFilter">Optional filter for role names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetRoles(string? roleNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(roleNameFilter) ? null : ToLikeString(roleNameFilter);
        var sql = $"""
            SELECT r.name AS role_name, o.name AS owner_name
            FROM sys.database_principals r
                LEFT JOIN sys.database_principals o ON o.principal_id = r.owning_principal_id
            WHERE r.type = 'R' AND r.is_fixed_role = 0 AND r.principal_id <> 0
                {(where is null ? string.Empty : "AND r.name LIKE @where ESCAPE '!'")}
            ORDER BY r.name
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL to create a role.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateRole(DmSqlServerRole role) =>
        $"CREATE ROLE {QuoteStoredName(role.Name)}"
        + (role.Owner is null ? string.Empty : $" AUTHORIZATION {QuoteStoredName(role.Owner)}");

    /// <summary>
    /// Creates SQL to change the owner of a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="owner">The owner.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlSetRoleOwner(string roleName, string owner) =>
        $"ALTER AUTHORIZATION ON ROLE::{QuoteStoredName(roleName)} TO {QuoteStoredName(owner)}";

    /// <summary>
    /// Creates SQL to rename a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="newRoleName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameRole(string roleName, string newRoleName) =>
        $"ALTER ROLE {QuoteStoredName(roleName)} WITH NAME = {QuoteStoredName(newRoleName)}";

    /// <summary>
    /// Creates SQL to drop a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropRole(string roleName) => $"DROP ROLE {QuoteStoredName(roleName)}";

    /// <summary>
    /// Creates SQL that lists the members of a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetRoleMembers(string roleName)
    {
        const string sql = """
            SELECT m.name
            FROM sys.database_role_members rm
                INNER JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
                INNER JOIN sys.database_principals m ON m.principal_id = rm.member_principal_id
            WHERE r.name = @roleName
            ORDER BY m.name
            """;
        return (sql, new { roleName });
    }

    /// <summary>
    /// Creates SQL to add a member to a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the user or role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlAddRoleMember(string roleName, string memberName) =>
        $"ALTER ROLE {QuoteStoredName(roleName)} ADD MEMBER {QuoteStoredName(memberName)}";

    /// <summary>
    /// Creates SQL to remove a member from a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the user or role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRemoveRoleMember(string roleName, string memberName) =>
        $"ALTER ROLE {QuoteStoredName(roleName)} DROP MEMBER {QuoteStoredName(memberName)}";

    #endregion // Role Strings

    #region Login Strings

    /// <summary>
    /// Creates SQL that lists the logins of the server that have a password, without those that SQL Server has itself.
    /// </summary>
    /// <param name="loginNameFilter">Optional filter for login names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetLogins(string? loginNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(loginNameFilter) ? null : ToLikeString(loginNameFilter);
        var sql = $"""
            SELECT
                l.name AS login_name,
                l.default_database_name AS default_database,
                CAST(1 - l.is_disabled AS bit) AS is_enabled,
                l.is_policy_checked AS checks_password_policy
            FROM sys.sql_logins l
            WHERE l.name NOT LIKE '##%' {(where is null ? string.Empty : "AND l.name LIKE @where ESCAPE '!'")}
            ORDER BY l.name
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL to create a login. SQL Server leaves the password out of its logs and traces.
    /// </summary>
    /// <param name="login">The login.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateLogin(DmSqlServerLogin login) =>
        $"CREATE LOGIN {QuoteStoredName(login.Name)} WITH {SqlLoginPassword(login)}"
        + $", CHECK_POLICY = {(login.ChecksPasswordPolicy ? "ON" : "OFF")}"
        + (
            login.DefaultDatabase is null
                ? string.Empty
                : $", DEFAULT_DATABASE = {QuoteStoredName(login.DefaultDatabase)}"
        );

    /// <summary>
    /// Creates SQL to change a login.
    /// </summary>
    /// <param name="login">The login as it should be.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlAlterLogin(DmSqlServerLogin login) =>
        $"ALTER LOGIN {QuoteStoredName(login.Name)} WITH "
        + (login.Password is null ? string.Empty : $"{SqlLoginPassword(login)}, ")
        + $"CHECK_POLICY = {(login.ChecksPasswordPolicy ? "ON" : "OFF")}"
        + (
            login.DefaultDatabase is null
                ? string.Empty
                : $", DEFAULT_DATABASE = {QuoteStoredName(login.DefaultDatabase)}"
        );

    /// <summary>
    /// Creates SQL to let a login connect, or not.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="isEnabled">Whether it can connect.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlSetLoginEnabled(string loginName, bool isEnabled) =>
        $"ALTER LOGIN {QuoteStoredName(loginName)} {(isEnabled ? "ENABLE" : "DISABLE")}";

    /// <summary>
    /// Creates SQL to rename a login.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="newLoginName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameLogin(string loginName, string newLoginName) =>
        $"ALTER LOGIN {QuoteStoredName(loginName)} WITH NAME = {QuoteStoredName(newLoginName)}";

    /// <summary>
    /// Creates SQL to drop a login.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropLogin(string loginName) => $"DROP LOGIN {QuoteStoredName(loginName)}";

    /// <summary>
    /// Creates the part of a statement that sets the password of a login.
    /// </summary>
    /// <param name="login">The login, with a password.</param>
    /// <returns>SQL clause.</returns>
    protected virtual string SqlLoginPassword(DmSqlServerLogin login) =>
        $"PASSWORD = N'{login.Password!.Replace("'", "''", StringComparison.Ordinal)}'";

    #endregion // Login Strings

    #region User Strings

    /// <summary>
    /// Creates SQL that lists the users of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="userNameFilter">Optional filter for user names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetUsers(string? userNameFilter = null)
    {
        // The first four are dbo, guest, INFORMATION_SCHEMA and sys
        var where = string.IsNullOrWhiteSpace(userNameFilter) ? null : ToLikeString(userNameFilter);
        var sql = $"""
            SELECT u.name AS user_name, l.name AS login_name, u.default_schema_name AS default_schema
            FROM sys.database_principals u
                LEFT JOIN sys.server_principals l ON l.sid = u.sid
            WHERE u.type IN ('S', 'U', 'G', 'E', 'X') AND u.principal_id > 4
                {(where is null ? string.Empty : "AND u.name LIKE @where ESCAPE '!'")}
            ORDER BY u.name
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL to create a user.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateUser(DmSqlServerUser user) =>
        $"CREATE USER {QuoteStoredName(user.Name)}"
        + (user.LoginName is null ? " WITHOUT LOGIN" : $" FOR LOGIN {QuoteStoredName(user.LoginName)}")
        + (user.DefaultSchema is null ? string.Empty : $" WITH DEFAULT_SCHEMA = {QuoteStoredName(user.DefaultSchema)}");

    /// <summary>
    /// Creates SQL to change the login and the default schema of a user.
    /// </summary>
    /// <param name="user">The user as it should be, with at least one of them.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlAlterUser(DmSqlServerUser user)
    {
        List<string> options =
        [
            .. user.LoginName is null ? Array.Empty<string>() : [$"LOGIN = {QuoteStoredName(user.LoginName)}"],
            .. user.DefaultSchema is null
                ? Array.Empty<string>()
                : [$"DEFAULT_SCHEMA = {QuoteStoredName(user.DefaultSchema)}"],
        ];
        return $"ALTER USER {QuoteStoredName(user.Name)} WITH {string.Join(", ", options)}";
    }

    /// <summary>
    /// Creates SQL to rename a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="newUserName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameUser(string userName, string newUserName) =>
        $"ALTER USER {QuoteStoredName(userName)} WITH NAME = {QuoteStoredName(newUserName)}";

    /// <summary>
    /// Creates SQL to drop a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropUser(string userName) => $"DROP USER {QuoteStoredName(userName)}";

    #endregion // User Strings

    #region Dependency Strings

    /// <summary>
    /// Creates SQL that lists what is bound to a table, such as views with SCHEMABINDING, security policies and computed columns.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetDependents(string? schemaName, string tableName)
    {
        // By default only db_owner may read sys.sql_expression_dependencies. Without the permission these refusals
        // are not found, and one fails the run with SQL Server's own error.
        const string sql = """
            IF HAS_PERMS_BY_NAME('sys.sql_expression_dependencies', 'OBJECT', 'SELECT') = 1
                SELECT DISTINCT
                    COL_NAME(d.referenced_id, d.referenced_minor_id) AS ColumnName,
                    CASE
                        WHEN d.referencing_class = 7 THEN 'filtered index ' + i.name
                        WHEN d.referencing_class = 9 THEN 'filtered statistics ' + s.name
                        WHEN o.type = 'V' THEN 'view ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                        WHEN o.type = 'SP' THEN 'security policy ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                        WHEN o.type = 'U' THEN 'computed column ' + COL_NAME(d.referencing_id, d.referencing_minor_id)
                        ELSE 'function ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                    END AS Dependent,
                    CASE WHEN d.referencing_id = d.referenced_id THEN 1 ELSE 0 END AS IsPartOfTable,
                    d.referencing_id AS DependentId
                FROM sys.sql_expression_dependencies d
                JOIN sys.objects o ON o.object_id = d.referencing_id
                LEFT JOIN sys.indexes i
                    ON d.referencing_class = 7 AND i.object_id = d.referencing_id AND i.index_id = d.referencing_minor_id
                LEFT JOIN sys.stats s
                    ON d.referencing_class = 9 AND s.object_id = d.referencing_id AND s.stats_id = d.referencing_minor_id
                WHERE d.referenced_id = OBJECT_ID(@table)
                  AND d.is_schema_bound_reference = 1
                  AND o.type NOT IN ('C', 'D')
            """;
        return (sql, new { table = GetSchemaQualifiedIdentifierName(schemaName, tableName) });
    }

    #endregion // Dependency Strings

    #region Trigger Strings

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetTablesWithTriggers(string? schemaName)
    {
        const string sql = """
            SELECT DISTINCT o.name
            FROM sys.triggers t
                INNER JOIN sys.objects o ON o.object_id = t.parent_id
            WHERE o.schema_id = SCHEMA_ID(@schemaName) AND o.type = 'U'
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName) });
    }

    /// <summary>
    /// Creates SQL that gets the triggers on a table.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetTriggers(
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(triggerNameFilter) ? null : ToLikeString(triggerNameFilter);
        var sql = $"""
            SELECT
                t.name AS Name,
                m.definition AS Definition,
                t.is_disabled AS IsDisabled,
                t.is_instead_of_trigger AS IsInsteadOf,
                t.is_not_for_replication AS IsNotForReplication,
                CASE m.execute_as_principal_id
                    WHEN -2 THEN 'OWNER'
                    ELSE USER_NAME(m.execute_as_principal_id)
                END AS ExecuteAs,
                (SELECT STRING_AGG(e.type_desc, ',') FROM sys.trigger_events e WHERE e.object_id = t.object_id) AS Events,
                CAST(
                    CASE
                        WHEN EXISTS (
                            SELECT 1 FROM sys.trigger_events e WHERE e.object_id = t.object_id AND (e.is_first = 1 OR e.is_last = 1)
                        ) THEN 1
                        ELSE 0
                    END AS bit
                ) AS HasOrder
            FROM sys.triggers t
                INNER JOIN sys.objects o ON o.object_id = t.parent_id
                LEFT JOIN sys.sql_modules m ON m.object_id = t.object_id
            WHERE t.parent_id = OBJECT_ID(@tableName) AND o.type = 'U'
                {(where is null ? string.Empty : "AND t.name LIKE @where ESCAPE '!'")}
            ORDER BY t.name
            """;
        return (sql, new { tableName = GetSchemaQualifiedIdentifierName(schemaName, tableName), where });
    }

    /// <summary>
    /// Creates SQL that gets the columns that a trigger uses of its own table, also through <c>inserted</c> and <c>deleted</c>.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetTriggerColumns(string? schemaName, string triggerName)
    {
        const string sql = """
            SELECT DISTINCT r.referenced_minor_name
            FROM sys.dm_sql_referenced_entities(@triggerName, 'OBJECT') r
            WHERE r.referenced_minor_name IS NOT NULL
                AND (
                    r.referenced_entity_name IN ('inserted', 'deleted')
                    OR r.referenced_id = (SELECT parent_id FROM sys.triggers WHERE object_id = OBJECT_ID(@triggerName))
                )
            """;
        return (sql, new { triggerName = QualifyTrigger(schemaName, triggerName) });
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlCreateTrigger(string? schemaName, string tableName, DmProviderTrigger trigger) =>
        SqlWriteTrigger("CREATE", schemaName, tableName, (DmSqlServerTrigger)trigger, isEnabled: true);

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlDropTrigger(string? schemaName, string tableName, DmProviderTrigger stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return [$"DROP TRIGGER {QualifyTrigger(schemaName, stored.Name)}"];
    }

    /// <inheritdoc/>
    /// <remarks>Renaming a trigger with <c>sp_rename</c> leaves the old name in its text, so a new one is created.</remarks>
    protected override IReadOnlyList<string> SqlChangeTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        DmProviderTrigger trigger
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(trigger);
        return stored.Name == trigger.Name
            ? SqlWriteTrigger(
                "ALTER",
                schemaName,
                tableName,
                (DmSqlServerTrigger)trigger,
                ((DmSqlServerTrigger)stored).IsEnabled
            )
            : base.SqlChangeTrigger(schemaName, tableName, stored, trigger);
    }

    /// <summary>
    /// Creates the SQL statements that create or alter a trigger, and turn it on or off.
    /// </summary>
    /// <param name="verb"><c>CREATE</c> or <c>ALTER</c>.</param>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="isEnabled">Whether the trigger is on after the first statement. Altering a trigger does not turn it on.</param>
    /// <returns>SQL statements.</returns>
    protected virtual IReadOnlyList<string> SqlWriteTrigger(
        string verb,
        string? schemaName,
        string tableName,
        DmSqlServerTrigger trigger,
        bool isEnabled
    )
    {
        ArgumentNullException.ThrowIfNull(trigger);
        var body = trigger.Body ?? throw new ArgumentException($"Trigger '{trigger.Name}' has no body.", nameof(trigger));
        var name = QualifyTrigger(schemaName, trigger.Name);
        var table = GetSchemaQualifiedIdentifierName(schemaName, tableName);
        var executeAs =
            trigger.ExecuteAs is null ? string.Empty
            : trigger.ExecuteAs.Equals("OWNER", StringComparison.OrdinalIgnoreCase) ? " WITH EXECUTE AS OWNER"
            : $" WITH EXECUTE AS N'{trigger.ExecuteAs.Replace("'", "''", StringComparison.Ordinal)}'";
        var write =
            $"{verb} TRIGGER {name} ON {table}{executeAs}"
            + $" {(trigger.Timing == DmSqlServerTriggerTiming.After ? "AFTER" : "INSTEAD OF")} {trigger.Events.ToString().ToUpperInvariant()}"
            + (trigger.IsNotForReplication ? " NOT FOR REPLICATION" : string.Empty)
            + $" AS\n{ReplaceSchemaPlaceholder(schemaName, body)}";
        return trigger.IsEnabled == isEnabled
            ? [write]
            : [write, $"{(trigger.IsEnabled ? "ENABLE" : "DISABLE")} TRIGGER {name} ON {table}"];
    }

    /// <summary>
    /// Writes the name of a trigger, which is in the schema of its table.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="triggerName">The name of the trigger, exactly as it is or will be stored.</param>
    /// <returns>The name, with its schema and in quotes.</returns>
    protected string QualifyTrigger(string? schemaName, string triggerName) =>
        $"{QuoteName(NormalizeSchemaName(schemaName) ?? DefaultSchema)}.{QuoteStoredName(triggerName)}";

    #endregion // Trigger Strings

    /// <summary>
    /// Refuses a condition that could contain more than a condition.
    /// </summary>
    private static void ValidateCondition(string condition)
    {
        // Text in brackets is a name, so a quote in it does not start a literal
        if (SqlToken().Matches(condition).Any(m => m.Value[0] == '[' && m.Value.IndexOfAny(['\'', '"']) >= 0))
        {
            throw new ArgumentException(
                "A name in brackets cannot have a quote in a condition",
                nameof(condition)
            );
        }

        // A parenthesis in a name does not count
        SqlExpressionValidator.ValidateCondition(
            SqlToken().Replace(condition, m => m.Value[0] == '[' ? "x" : m.Value),
            nameof(condition)
        );
    }

    private static string ToTextLiteral(string text) => $"N'{text.Replace("'", "''", StringComparison.Ordinal)}'";

    private static string GetParameterName(string columnName, int index) =>
        ParameterName().IsMatch(columnName) ? $"@{columnName}" : $"@p{index}";

    [GeneratedRegex(@"\A\w{1,100}\z")]
    private static partial Regex ParameterName();
}
