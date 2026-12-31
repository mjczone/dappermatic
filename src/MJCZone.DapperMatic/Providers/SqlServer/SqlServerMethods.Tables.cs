using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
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
        schemaName = NormalizeSchemaName(schemaName);

        var where = string.IsNullOrWhiteSpace(tableNameFilter) ? null : ToLikeString(tableNameFilter);

        // columns
        var columnsSql = $"""
            SELECT
                t.TABLE_SCHEMA AS schema_name,
                t.TABLE_NAME AS table_name,
                c.COLUMN_NAME AS column_name,
                c.ORDINAL_POSITION AS column_ordinal,
                c.COLUMN_DEFAULT AS column_default,
                case when (ISNULL(pk.CONSTRAINT_NAME, '') = '') then 0 else 1 end AS is_primary_key,
                pk.CONSTRAINT_NAME AS pk_constraint_name,
                case when (c.IS_NULLABLE = 'YES') then 1 else 0 end AS is_nullable,
                COLUMNPROPERTY(object_id(t.TABLE_SCHEMA+'.'+t.TABLE_NAME), c.COLUMN_NAME, 'IsIdentity') AS is_identity,
                c.DATA_TYPE AS data_type,
                c.CHARACTER_MAXIMUM_LENGTH AS max_length,
                c.NUMERIC_PRECISION AS numeric_precision,
                c.DATETIME_PRECISION AS datetime_precision,
                c.NUMERIC_SCALE AS numeric_scale,
                computed.definition AS generated_expression,
                COALESCE(computed.is_persisted, 0) AS is_stored,
                TRY_CONVERT(bigint, numbers.seed_value) AS identity_start,
                TRY_CONVERT(bigint, numbers.increment_value) AS identity_step,
                (SELECT CONVERT(nvarchar(4000), p.value) FROM sys.extended_properties p
                    WHERE p.class = 1 AND p.minor_id = 0 AND p.name = '{CommentProperty}'
                        AND p.major_id = OBJECT_ID(QUOTENAME(t.TABLE_SCHEMA) + '.' + QUOTENAME(t.TABLE_NAME))) AS table_comment,
                (SELECT CONVERT(nvarchar(4000), p.value) FROM sys.extended_properties p
                    WHERE p.class = 1 AND p.name = '{CommentProperty}'
                        AND p.major_id = OBJECT_ID(QUOTENAME(t.TABLE_SCHEMA) + '.' + QUOTENAME(t.TABLE_NAME))
                        AND p.minor_id = COLUMNPROPERTY(p.major_id, c.COLUMN_NAME, 'ColumnId')) AS column_comment,
                c.COLLATION_NAME AS collation_name,
                CONVERT(sysname, DATABASEPROPERTYEX(DB_NAME(), 'Collation')) AS database_collation

            FROM INFORMATION_SCHEMA.TABLES t
                LEFT OUTER JOIN INFORMATION_SCHEMA.COLUMNS c ON t.TABLE_SCHEMA = c.TABLE_SCHEMA and t.TABLE_NAME = c.TABLE_NAME
                LEFT OUTER JOIN sys.computed_columns computed
                    ON computed.object_id = OBJECT_ID(QUOTENAME(t.TABLE_SCHEMA) + '.' + QUOTENAME(t.TABLE_NAME)) AND computed.name = c.COLUMN_NAME
                LEFT OUTER JOIN sys.identity_columns numbers
                    ON numbers.object_id = OBJECT_ID(QUOTENAME(t.TABLE_SCHEMA) + '.' + QUOTENAME(t.TABLE_NAME)) AND numbers.name = c.COLUMN_NAME
                LEFT OUTER JOIN (
                    SELECT tc.TABLE_SCHEMA, tc.TABLE_NAME, ccu.COLUMN_NAME, ccu.CONSTRAINT_NAME
                    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS AS tc
                        INNER JOIN INFORMATION_SCHEMA.CONSTRAINT_COLUMN_USAGE AS ccu
                            ON tc.CONSTRAINT_SCHEMA = ccu.CONSTRAINT_SCHEMA AND tc.CONSTRAINT_NAME = ccu.CONSTRAINT_NAME
                    WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY' AND tc.TABLE_SCHEMA = @schemaName
                ) pk ON t.TABLE_SCHEMA = pk.TABLE_SCHEMA and t.TABLE_NAME = pk.TABLE_NAME and c.COLUMN_NAME = pk.COLUMN_NAME

            WHERE t.TABLE_TYPE = 'BASE TABLE'
                AND t.TABLE_SCHEMA = @schemaName
                {(string.IsNullOrWhiteSpace(where) ? null : " AND t.TABLE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY t.TABLE_SCHEMA, t.TABLE_NAME, c.ORDINAL_POSITION
            """;
        var columnResults = await QueryAsync<(
            string schema_name,
            string table_name,
            string column_name,
            int column_ordinal,
            string column_default,
            bool is_primary_key,
            string pk_constraint_name,
            bool is_nullable,
            bool is_identity,
            string data_type,
            int? max_length,
            int? numeric_precision,
            int? datetime_precision,
            int? numeric_scale,
            string? generated_expression,
            bool is_stored,
            long? identity_start,
            long? identity_step,
            string? table_comment,
            string? column_comment,
            string? collation_name,
            string? database_collation
        )>(db, columnsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // get primary key, unique key, and indexes in a single query
        var constraintsSql = $"""
            SELECT sh.name AS schema_name,
                i.name AS constraint_name,
                t.name AS table_name,
                c.name AS column_name,
                ic.key_ordinal AS column_key_ordinal,
                ic.is_descending_key AS is_desc,
                i.is_unique,
                i.is_primary_key,
                i.is_unique_constraint
            FROM sys.indexes i
                INNER JOIN sys.index_columns ic
                    ON i.index_id = ic.index_id AND i.object_id = ic.object_id
                INNER JOIN sys.tables AS t
                    ON t.object_id = i.object_id
                INNER JOIN sys.columns c
                    ON t.object_id = c.object_id AND ic.column_id = c.column_id
                INNER JOIN sys.objects AS syso
                    ON syso.object_id = t.object_id AND syso.is_ms_shipped = 0
                INNER JOIN sys.schemas AS sh
                    ON sh.schema_id = t.schema_id
                INNER JOIN information_schema.schemata sch
                    ON sch.schema_name = sh.name
            WHERE
                sh.name = @schemaName
                AND (i.is_primary_key = 1 OR i.is_unique_constraint = 1)
                -- the partition column is not part of the key
                AND ic.key_ordinal > 0
                {(string.IsNullOrWhiteSpace(where) ? null : " AND t.name LIKE @where ESCAPE '!'")}
            ORDER BY sh.name, i.name, ic.key_ordinal
            """;
        var constraintResults = await QueryAsync<(
            string schema_name,
            string constraint_name,
            string table_name,
            string column_name,
            int column_key_ordinal,
            bool is_desc,
            bool is_unique,
            bool is_primary_key,
            bool is_unique_constraint
        )>(db, constraintsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var allIndexes = await GetIndexesInternalAsync(db, schemaName, tableNameFilter, null, tx, cancellationToken)
            .ConfigureAwait(false);

        // By object ids, not names: constraint names repeat across schemas (a schema per tenant), and the columns of
        // a composite key pair up only by their position in it.
        var foreignKeysSql = $"""
            SELECT
                sh.name AS schema_name,
                t.name AS table_name,
                c.name AS column_name,
                fk.name AS constraint_name,
                rsh.name AS referenced_schema_name,
                rt.name AS referenced_table_name,
                rc.name AS referenced_column_name,
                REPLACE(fk.update_referential_action_desc, '_', ' ') AS update_rule,
                REPLACE(fk.delete_referential_action_desc, '_', ' ') AS delete_rule
            FROM sys.foreign_keys fk
                INNER JOIN sys.tables t ON t.object_id = fk.parent_object_id
                INNER JOIN sys.schemas sh ON sh.schema_id = t.schema_id
                INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
                INNER JOIN sys.columns c ON c.object_id = fkc.parent_object_id AND c.column_id = fkc.parent_column_id
                INNER JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
                INNER JOIN sys.schemas rsh ON rsh.schema_id = rt.schema_id
                INNER JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
            WHERE
                sh.name = @schemaName
                {(string.IsNullOrWhiteSpace(where) ? null : " AND t.name LIKE @where ESCAPE '!'")}
            ORDER BY sh.name, t.name, fk.name, fkc.constraint_column_id
            """;
        var foreignKeyResults = await QueryAsync<(
            string schema_name,
            string table_name,
            string column_name,
            string constraint_name,
            string referenced_schema_name,
            string referenced_table_name,
            string referenced_column_name,
            string update_rule,
            string delete_rule
        )>(db, foreignKeysSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var checkConstraintsSql = $"""

                        select
                            schema_name(t.schema_id) AS schema_name,
                            t.[name] AS table_name,
                            col.[name] AS column_name,
                            con.[name] AS constraint_name,
                            con.[definition] AS check_expression
                        from sys.check_constraints con
                            left outer join sys.objects t on con.parent_object_id = t.object_id
                            left outer join sys.all_columns col on con.parent_column_id = col.column_id and con.parent_object_id = col.object_id
                        where
                            con.[definition] IS NOT NULL
                            and schema_name(t.schema_id) = @schemaName
                            {(
                string.IsNullOrWhiteSpace(where) ? null : " AND t.[name] LIKE @where ESCAPE '!'"
            )}
                        order by schema_name, table_name, column_name, constraint_name

            """;
        var checkConstraintResults = await QueryAsync<(
            string schema_name,
            string table_name,
            string? column_name,
            string constraint_name,
            string check_expression
        )>(db, checkConstraintsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var defaultConstraintsSql = $"""

                        select
                            schema_name(t.schema_id) AS schema_name,
                            t.[name] AS table_name,
                            col.[name] AS column_name,
                            con.[name] AS constraint_name,
                            con.[definition] AS default_expression
                        from sys.default_constraints con
                            left outer join sys.objects t on con.parent_object_id = t.object_id
                            left outer join sys.all_columns col on con.parent_column_id = col.column_id and con.parent_object_id = col.object_id
                        where
                            schema_name(t.schema_id) = @schemaName
                            {(
                string.IsNullOrWhiteSpace(where) ? null : " AND t.[name] LIKE @where ESCAPE '!'"
            )}
                        order by schema_name, table_name, column_name, constraint_name

            """;
        var defaultConstraintResults = await QueryAsync<(
            string schema_name,
            string table_name,
            string column_name,
            string constraint_name,
            string default_expression
        )>(db, defaultConstraintsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var tables = new List<DmTable>();

        foreach (var tableColumns in columnResults.GroupBy(r => new { r.schema_name, r.table_name }))
        {
            var tableName = tableColumns.Key.table_name;
            var tableConstraints = constraintResults
                .Where(t =>
                    t.schema_name.Equals(schemaName, StringComparison.OrdinalIgnoreCase)
                    && t.table_name.Equals(tableName, StringComparison.OrdinalIgnoreCase)
                )
                .ToArray();
            var foreignKeyConstraints = foreignKeyResults
                .Where(t =>
                    t.schema_name.Equals(schemaName, StringComparison.OrdinalIgnoreCase)
                    && t.table_name.Equals(tableName, StringComparison.OrdinalIgnoreCase)
                )
                .GroupBy(t => new
                {
                    t.schema_name,
                    t.table_name,
                    t.constraint_name,
                    t.referenced_schema_name,
                    t.referenced_table_name,
                    t.update_rule,
                    t.delete_rule,
                })
                .Select(gb =>
                {
                    return new DmForeignKeyConstraint(
                        gb.Key.schema_name,
                        gb.Key.table_name,
                        gb.Key.constraint_name,
                        gb.Select(c => new DmOrderedColumn(c.column_name)).ToArray(),
                        gb.Key.referenced_table_name,
                        gb.Select(c => new DmOrderedColumn(c.referenced_column_name)).ToArray(),
                        gb.Key.delete_rule.ToForeignKeyAction(),
                        gb.Key.update_rule.ToForeignKeyAction(),
                        OtherSchemaOrNull(gb.Key.schema_name, gb.Key.referenced_schema_name)
                    );
                })
                .ToArray();
            var checkConstraints = checkConstraintResults
                .Where(t =>
                    t.schema_name.Equals(schemaName, StringComparison.OrdinalIgnoreCase)
                    && t.table_name.Equals(tableName, StringComparison.OrdinalIgnoreCase)
                )
                .Select(c => new DmCheckConstraint(
                    c.schema_name,
                    c.table_name,
                    c.column_name,
                    c.constraint_name,
                    c.check_expression
                ))
                .ToArray();
            var defaultConstraints = defaultConstraintResults
                .Where(t =>
                    t.schema_name.Equals(schemaName, StringComparison.OrdinalIgnoreCase)
                    && t.table_name.Equals(tableName, StringComparison.OrdinalIgnoreCase)
                )
                .Select(c => new DmDefaultConstraint(
                    c.schema_name,
                    c.table_name,
                    c.column_name,
                    c.constraint_name,
                    c.default_expression
                ))
                .ToArray();

            // extract primary key information from constraints query
            var primaryKeyConstraintInfo = tableConstraints.Where(t => t.is_primary_key).ToArray();
            var primaryKeyConstraint =
                primaryKeyConstraintInfo.Length > 0
                    ? new DmPrimaryKeyConstraint(
                        primaryKeyConstraintInfo[0].schema_name,
                        primaryKeyConstraintInfo[0].table_name,
                        primaryKeyConstraintInfo[0].constraint_name,
                        primaryKeyConstraintInfo
                            .OrderBy(t => t.column_key_ordinal)
                            .Select(t => new DmOrderedColumn(
                                t.column_name,
                                t.is_desc ? DmColumnOrder.Descending : DmColumnOrder.Ascending
                            ))
                            .ToArray()
                    )
                    : null;

            // extract unique constraint information from constraints query
            var uniqueConstraintsInfo = tableConstraints
                .Where(t => t is { is_unique_constraint: true, is_primary_key: false })
                .GroupBy(t => new
                {
                    t.schema_name,
                    t.table_name,
                    t.constraint_name,
                })
                .ToArray();
            var uniqueConstraints = uniqueConstraintsInfo
                .Select(t => new DmUniqueConstraint(
                    t.Key.schema_name,
                    t.Key.table_name,
                    t.Key.constraint_name,
                    t.OrderBy(c => c.column_key_ordinal)
                        .Select(c => new DmOrderedColumn(
                            c.column_name,
                            c.is_desc ? DmColumnOrder.Descending : DmColumnOrder.Ascending
                        ))
                        .ToArray()
                ))
                .ToArray();

            var indexes = allIndexes
                .Where(i =>
                    i.TableName.Equals(tableName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(i.SchemaName, schemaName, StringComparison.OrdinalIgnoreCase)
                )
                .ToArray();

            var columns = new List<DmColumn>();
            foreach (var tableColumn in tableColumns)
            {
                var columnIsUniqueViaUniqueConstraintOrIndex =
                    uniqueConstraints.Any(dxuc =>
                        dxuc.Columns.Count == 1
                        && dxuc.Columns.Any(c =>
                            c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    || indexes.Any(i =>
                        i is { IsUnique: true, Condition: null, Columns.Count: 1 }
                        && i.Columns.Any(c =>
                            c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                    );

                var columnIsPartOfIndex = indexes.Any(i =>
                    i.Columns.Any(c => c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase))
                );

                var foreignKeyConstraint = foreignKeyConstraints.FirstOrDefault(c =>
                    c.SourceColumns.Any(doc =>
                        doc.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                    )
                );

                var foreignKeyColumnIndex = foreignKeyConstraint
                    ?.SourceColumns.Select((c, i) => new { c, i })
                    .FirstOrDefault(c =>
                        c.c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                    )
                    ?.i;

                var dotnetTypeDescriptor = GetDotnetTypeOfStoredColumn(tableColumn.data_type);

                var isUnicode =
                    dotnetTypeDescriptor.IsUnicode == true
                    || tableColumn.data_type.StartsWith("nvarchar", StringComparison.OrdinalIgnoreCase)
                    || tableColumn.data_type.StartsWith("nchar", StringComparison.OrdinalIgnoreCase)
                    || tableColumn.data_type.StartsWith("ntext", StringComparison.OrdinalIgnoreCase);

                // Normalize SQL Server MAX types to -1
                // CHARACTER_MAXIMUM_LENGTH returns -1 for VARCHAR(MAX), NVARCHAR(MAX), VARBINARY(MAX)
                // but may return NULL in some cases (e.g., when created without explicit length specification)
                int? normalizedLength = tableColumn.max_length;
                if (normalizedLength.HasValue && normalizedLength.Value == -1)
                {
                    // Preserve -1 for MAX types
                    normalizedLength = -1;
                }
                // If length is null, check if it's an unlimited/MAX type
                else if (!normalizedLength.HasValue)
                {
                    // These types are always unlimited
                    if (
                        tableColumn.data_type.Equals("text", StringComparison.OrdinalIgnoreCase)
                        || tableColumn.data_type.Equals("ntext", StringComparison.OrdinalIgnoreCase)
                        || tableColumn.data_type.Equals("image", StringComparison.OrdinalIgnoreCase)
                        || tableColumn.data_type.Equals("xml", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        normalizedLength = -1;
                    }
                    // VARCHAR/NVARCHAR/VARBINARY with NULL length are MAX types
                    // (CHARACTER_MAXIMUM_LENGTH may return NULL instead of -1 for MAX types)
                    else if (
                        tableColumn.data_type.Equals("varchar", StringComparison.OrdinalIgnoreCase)
                        || tableColumn.data_type.Equals("nvarchar", StringComparison.OrdinalIgnoreCase)
                        || tableColumn.data_type.Equals("varbinary", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        normalizedLength = -1;
                    }
                }

                // Construct full provider data type including length/precision/scale
                var fullProviderDataType = tableColumn.data_type;
                if (normalizedLength.HasValue)
                {
                    if (
                        (normalizedLength.Value == -1 || normalizedLength.Value == int.MaxValue)
                        && (
                            tableColumn.data_type.Equals("varchar", StringComparison.OrdinalIgnoreCase)
                            || tableColumn.data_type.Equals("nvarchar", StringComparison.OrdinalIgnoreCase)
                            || tableColumn.data_type.Equals("varbinary", StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    {
                        fullProviderDataType += "(max)";
                    }
                    else if (normalizedLength.Value > 0 && normalizedLength.Value != int.MaxValue)
                    {
                        fullProviderDataType += $"({normalizedLength.Value})";
                    }
                }
                else if (
                    tableColumn.datetime_precision is >= 0 and < 7
                    && tableColumn.data_type.ToLowerInvariant() is "datetime2" or "datetimeoffset" or "time"
                )
                {
                    // Seven digits is what these types have when none are stated
                    fullProviderDataType += $"({tableColumn.datetime_precision})";
                }
                else if (tableColumn.numeric_precision.HasValue)
                {
                    // Skip precision for types that don't support it in SQL Server DDL
                    var typeLower = tableColumn.data_type.ToLowerInvariant();
                    var isIntegerType = typeLower is "tinyint" or "smallint" or "int" or "bigint" or "bit";
                    var isMoneyType = typeLower is "money" or "smallmoney";
                    var isFixedType = typeLower is "real" or "uniqueidentifier" or "xml" or "rowversion" or "timestamp";
                    var isDateTimeWithoutPrecision = typeLower is "date" or "datetime" or "smalldatetime";

                    if (!isIntegerType && !isMoneyType && !isFixedType && !isDateTimeWithoutPrecision)
                    {
                        if (tableColumn.numeric_scale.HasValue)
                        {
                            fullProviderDataType +=
                                $"({tableColumn.numeric_precision.Value},{tableColumn.numeric_scale.Value})";
                        }
                        else
                        {
                            fullProviderDataType += $"({tableColumn.numeric_precision.Value})";
                        }
                    }
                }

                var column = new DmColumn(
                    tableColumn.schema_name,
                    tableColumn.table_name,
                    tableColumn.column_name,
                    dotnetTypeDescriptor.DotnetType,
                    new Dictionary<DbProviderType, string> { { ProviderType, fullProviderDataType } },
                    normalizedLength,
                    tableColumn.numeric_precision,
                    tableColumn.numeric_scale,
                    tableColumn.is_nullable,
                    primaryKeyConstraint != null
                        && primaryKeyConstraint.Columns.Any(c =>
                            c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        ),
                    tableColumn.is_identity,
                    columnIsUniqueViaUniqueConstraintOrIndex,
                    isUnicode,
                    columnIsPartOfIndex,
                    foreignKeyConstraint != null,
                    foreignKeyConstraint?.ReferencedTableName,
                    foreignKeyConstraint?.ReferencedColumns.ElementAtOrDefault(foreignKeyColumnIndex ?? 0)?.ColumnName,
                    foreignKeyConstraint?.OnDelete,
                    foreignKeyConstraint?.OnUpdate,
                    checkExpression: checkConstraints
                        .FirstOrDefault(c =>
                            !string.IsNullOrWhiteSpace(c.ColumnName)
                            && c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Expression,
                    defaultExpression: defaultConstraints
                        .FirstOrDefault(c =>
                            !string.IsNullOrWhiteSpace(c.ColumnName)
                            && c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Expression,
                    referencedSchemaName: foreignKeyConstraint?.ReferencedSchemaName,
                    generatedExpression: tableColumn.generated_expression is { } generated
                        ? SqlExpressionText.StripParentheses(generated)
                        : null,
                    isStored: tableColumn.is_stored
                );

                SetStoredAutoIncrement(column, tableColumn.identity_start, tableColumn.identity_step);
                column.Comment = string.IsNullOrEmpty(tableColumn.column_comment) ? null : tableColumn.column_comment;

                // The collation of a computed column comes from its expression
                column.StoredCollation = tableColumn.collation_name;
                if (
                    tableColumn.collation_name is { } collation
                    && tableColumn.generated_expression is null
                    && !collation.Equals(tableColumn.database_collation, StringComparison.OrdinalIgnoreCase)
                )
                {
                    column.SetCollation(ProviderType, collation);
                }

                // Apply standardized auto-increment detection
                column.IsAutoIncrement = DetermineIsAutoIncrement(
                    column,
                    tableColumn.is_identity,
                    tableColumn.data_type
                );

                columns.Add(column);
            }

            var table = new DmTable(
                schemaName,
                tableName,
                [.. columns],
                primaryKeyConstraint,
                checkConstraints,
                defaultConstraints,
                uniqueConstraints,
                foreignKeyConstraints,
                indexes
            );
            var tableComment = tableColumns.First().table_comment;
            table.Comment = string.IsNullOrEmpty(tableComment) ? null : tableComment;
            tables.Add(table);
        }

        return tables;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// SQL Server refuses while a policy protects the table, so the policies that are only for this table go along with it, as
    /// they do on PostgreSQL. It also refuses to drop a temporal table, so its versioning is turned off first. The table with
    /// its history stays, as an ordinary table.
    /// </remarks>
    public override async Task<bool> DropTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var stored = await GetStoredPoliciesAsync(db, schemaName, tableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        var own = stored.Where(p => !p.CoversOtherTables).ToList();
        var (sql, parameters) = SqlIsTemporalTable(schemaName, tableName);
        var isTemporal = await ExecuteScalarAsync<bool>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        if (own.Count == 0 && !isTemporal)
        {
            return await base.DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        // In one transaction, so that a table that cannot be dropped keeps its policies and its versioning
        async Task<bool> DropAsync(IDbTransaction? transaction)
        {
            List<string> statements = [.. own.SelectMany(GetPolicyDropStatements)];
            if (isTemporal)
            {
                statements.Add(SqlTurnOffVersioning(schemaName, tableName));
            }

            await ExecuteTogetherAsync(db, statements, transaction, cancellationToken).ConfigureAwait(false);
            return await base.DropTableIfExistsAsync(db, schemaName, tableName, transaction, cancellationToken)
                .ConfigureAwait(false);
        }

        return await InTransactionAsync(db, tx, DropAsync, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task<List<DmIndex>> GetIndexesInternalAsync(
        IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var whereSchemaLike = string.IsNullOrWhiteSpace(schemaName) ? null : ToLikeString(schemaName);
        var whereTableLike = string.IsNullOrWhiteSpace(tableNameFilter) ? null : ToLikeString(tableNameFilter);
        var whereIndexLike = string.IsNullOrWhiteSpace(indexNameFilter) ? null : ToLikeString(indexNameFilter);

        // SQL Server 2019 and 2022 added these
        var version = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var optimizesForSequentialKey = version >= new Version(15, 0) ? "ind.optimize_for_sequential_key" : "0";
        var columnstoreOrder = version >= new Version(16, 0) ? "ic.column_store_order_ordinal" : "0";

        var sql = $"""
            SELECT
                SCHEMA_NAME(t.schema_id) as schema_name,
                t.name as table_name,
                ind.name as index_name,
                col.name as column_name,
                ind.is_unique as is_unique,
                ic.is_included_column as is_included_column,
                ic.is_descending_key as is_descending_key,
                ind.filter_definition as condition,
                CAST(ind.type AS int) as index_type,
                CAST({columnstoreOrder} AS int) as columnstore_order,
                CAST(ind.fill_factor AS int) as fill_factor,
                COALESCE((
                    SELECT CAST(MAX(p.data_compression) AS int) FROM sys.partitions p
                    WHERE p.object_id = ind.object_id AND p.index_id = ind.index_id
                ), 0) as compression,
                ind.ignore_dup_key as ignores_duplicate_keys,
                -- what DmSqlServerIndex cannot describe
                CASE
                    WHEN ind.type NOT IN (1, 2, 5, 6) THEN LOWER(ind.type_desc)
                    WHEN ind.is_disabled = 1 THEN 'disabled'
                    WHEN ind.is_padded = 1 THEN 'padded'
                    WHEN ind.type IN (1, 2) AND (ind.allow_row_locks = 0 OR ind.allow_page_locks = 0) THEN 'lock settings'
                    WHEN {optimizesForSequentialKey} = 1 THEN 'optimized for sequential keys'
                    WHEN ds.is_default = 0 THEN 'filegroup or partitions'
                    WHEN ind.type = 6 AND EXISTS (
                        SELECT 1 FROM sys.index_columns ic
                        WHERE ic.object_id = ind.object_id AND ic.index_id = ind.index_id AND {columnstoreOrder} > 0
                    ) THEN 'order of a nonclustered columnstore index'
                    WHEN 1 < (
                        SELECT COUNT(DISTINCT p.data_compression) FROM sys.partitions p
                        WHERE p.object_id = ind.object_id AND p.index_id = ind.index_id
                    ) THEN 'different compression in each partition'
                END as other_features
            FROM sys.indexes ind
                INNER JOIN sys.tables t ON ind.object_id = t.object_id
                INNER JOIN sys.index_columns ic ON  ind.object_id = ic.object_id and ind.index_id = ic.index_id
                INNER JOIN sys.columns col ON ic.object_id = col.object_id and ic.column_id = col.column_id
                LEFT JOIN sys.data_spaces ds ON ds.data_space_id = ind.data_space_id
            WHERE
                ind.is_primary_key = 0 AND ind.is_unique_constraint = 0 AND t.is_ms_shipped = 0
                -- the partition column is neither a key nor included; a columnstore index has no key
                AND (ic.key_ordinal > 0 OR ic.is_included_column = 1 OR ind.type NOT IN (1, 2))
                {(
                string.IsNullOrWhiteSpace(whereSchemaLike)
                    ? null
                    : " AND SCHEMA_NAME(t.schema_id) LIKE @whereSchemaLike ESCAPE '!'"
            )}
                {(string.IsNullOrWhiteSpace(whereTableLike) ? null : " AND t.name LIKE @whereTableLike ESCAPE '!'")}
                {(string.IsNullOrWhiteSpace(whereIndexLike) ? null : " AND ind.name LIKE @whereIndexLike ESCAPE '!'")}
            ORDER BY schema_name, table_name, index_name, ic.key_ordinal, columnstore_order, ic.index_column_id
            """;

        var results = await QueryAsync<(
            string schema_name,
            string table_name,
            string index_name,
            string column_name,
            bool is_unique,
            bool is_included_column,
            bool is_descending_key,
            string? condition,
            int index_type,
            int columnstore_order,
            int fill_factor,
            int compression,
            bool ignores_duplicate_keys,
            string? other_features
        )>(
                db,
                sql,
                new
                {
                    whereSchemaLike,
                    whereTableLike,
                    whereIndexLike,
                },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        return
        [
            .. results
                .GroupBy(r => (r.schema_name, r.table_name, r.index_name))
                .Select(g =>
                {
                    var first = g.First();
                    var isColumnstore = first.index_type is 5 or 6;

                    // A columnstore index has no key, and reports its columns as included. A clustered one has every column, and
                    // only those that it is ordered by are in the model.
                    var hasKey = g.Any(r => !r.is_included_column);
                    var keys = first.index_type == 5
                        ? g.Where(r => r.columnstore_order > 0)
                        : g.Where(r => !hasKey || !r.is_included_column);
                    var index = new DmSqlServerIndex(
                        g.Key.schema_name,
                        g.Key.table_name,
                        g.Key.index_name,
                        [
                            .. keys.Select(r => new DmOrderedColumn(
                                r.column_name,
                                r.is_descending_key ? DmColumnOrder.Descending : DmColumnOrder.Ascending
                            )),
                        ],
                        first.is_unique,
                        isClustered: first.index_type is 1 or 5,
                        isColumnstore
                    )
                    {
                        IncludedColumns =
                        [
                            .. g.Where(r => hasKey && !isColumnstore && r.is_included_column).Select(r => r.column_name),
                        ],
                        Condition = first.condition is { } condition
                            ? SqlExpressionText.StripParentheses(condition)
                            : null,
                        FillFactor = first.fill_factor,
                        Compression = first.compression switch
                        {
                            1 => DmSqlServerCompression.Row,
                            2 => DmSqlServerCompression.Page,
                            4 => DmSqlServerCompression.ColumnstoreArchive,
                            _ => DmSqlServerCompression.Default,
                        },
                        IgnoreDuplicateKeys = first.ignores_duplicate_keys,
                        OtherFeatures = first.other_features,
                    };

                    // An index that every database can have is not one for SQL Server only
                    return index.GetFeatures().Any() ? index : index.ToShared();
                }),
        ];
    }
}
