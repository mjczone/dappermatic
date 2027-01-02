using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <summary>
    /// Retrieves a list of tables and their metadata from the PostgreSQL database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name to filter tables.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of <see cref="DmTable"/> objects representing the tables and their metadata.</returns>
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
        // we could use information_schema but it's SOOO SLOW! unbearable really,
        // so we will use pg_catalog instead
        var columnsSql = $"""

                        SELECT
                            schemas.nspname as schema_name,
                            tables.relname as table_name,
                            columns.attname as column_name,
                            columns.attnum as column_ordinal,
                            pg_get_expr(column_defs.adbin, column_defs.adrelid) as column_default,
                            case when (coalesce(primarykeys.conname, '') = '') then 0 else 1 end AS is_primary_key,
                            primarykeys.conname as pk_constraint_name,
                            case when columns.attnotnull then 0 else 1 end AS is_nullable,
                            case when (columns.attidentity = '') then 0 else 1 end as is_identity,
                            types.typname as data_type,
                        	case
                                when coalesce(elements.typtype, types.typtype) in ('e', 'd')
                                    then case when coalesce(elements.typnamespace, types.typnamespace) = tables.relnamespace then '' else quote_ident(type_schemas.nspname) || '.' end
                                        || quote_ident(coalesce(elements.typname, types.typname)) || case when elements.oid is null then '' else '[]' end
                                else format_type(columns.atttypid, columns.atttypmod)
                            end as data_type_ext,
                            columns.attidentity = '' and pg_get_serial_sequence(quote_ident(schemas.nspname) || '.' || quote_ident(tables.relname), columns.attname) is not null as is_serial,
                            case
                                when types.typtype = 'e' then 'text'
                                when types.typtype = 'd' then format_type(types.typbasetype, types.typtypmod)
                                when elements.typtype = 'e' then 'text[]'
                                when elements.typtype = 'd' then format_type(elements.typbasetype, elements.typtypmod) || '[]'
                            end as base_data_type,
                            columns.attgenerated::text as generated,
                            obj_description(tables.oid, 'pg_class') as table_comment,
                            col_description(tables.oid, columns.attnum) as column_comment,
                            sequences.seqstart as sequence_start,
                            sequences.seqincrement as sequence_step,
                            collations.collname::text as collation_name,
                            '"' || replace(collation_schemas.nspname, '"', '""') || '"."' || replace(collations.collname, '"', '""') || '"' as full_collation_name,
                            collations.oid = types.typcollation as is_default_collation,
                            pg_collation_is_visible(collations.oid) as is_visible_collation
                        FROM pg_catalog.pg_attribute AS columns
                            join pg_catalog.pg_type as types on columns.atttypid = types.oid
                            left outer join pg_catalog.pg_type as elements on types.typcategory = 'A' and types.typelem = elements.oid
                            join pg_catalog.pg_namespace as type_schemas on type_schemas.oid = coalesce(elements.typnamespace, types.typnamespace)
                            JOIN pg_catalog.pg_class AS tables ON columns.attrelid = tables.oid and tables.relkind IN ('r', 'p') and tables.relpersistence = 'p'
                            JOIN pg_catalog.pg_namespace AS schemas ON tables.relnamespace = schemas.oid
                            left outer join pg_catalog.pg_sequence as sequences on sequences.seqrelid = pg_get_serial_sequence(quote_ident(schemas.nspname) || '.' || quote_ident(tables.relname), columns.attname)::regclass
                            left outer join pg_catalog.pg_collation as collations on columns.attcollation = collations.oid
                            left outer join pg_catalog.pg_namespace as collation_schemas on collations.collnamespace = collation_schemas.oid
                            left outer join pg_catalog.pg_attrdef as column_defs on columns.attrelid = column_defs.adrelid and columns.attnum = column_defs.adnum
                            left outer join pg_catalog.pg_constraint as primarykeys on columns.attnum=ANY(primarykeys.conkey) AND primarykeys.conrelid = tables.oid and primarykeys.contype = 'p'
                        where
                            schemas.nspname not like 'pg\_%' and schemas.nspname != 'information_schema' and columns.attnum > 0 and not columns.attisdropped
                            AND lower(schemas.nspname) = @schemaName
                            AND tables.relname NOT IN ('spatial_ref_sys', 'geometry_columns', 'geography_columns', 'raster_columns', 'raster_overviews')
                            {(
                string.IsNullOrWhiteSpace(where) ? null : " AND lower(tables.relname) LIKE @where ESCAPE '!'"
            )}
                        order by schema_name, table_name, column_ordinal;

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
            string data_type_ext,
            bool is_serial,
            string? base_data_type,
            string generated,
            string? table_comment,
            string? column_comment,
            long? sequence_start,
            long? sequence_step,
            string? collation_name,
            string? full_collation_name,
            bool? is_default_collation,
            bool? is_visible_collation
        )>(db, columnsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // get indexes
        var indexes = await GetIndexesInternalAsync(db, schemaName, tableNameFilter, null, tx, cancellationToken)
            .ConfigureAwait(false);

        // get primary key, unique key, foreign key and check constraints in a single query
        var constraintsSql = $"""

                        select
                            schemas.nspname as schema_name,
                            tables.relname as table_name,
                            r.conname as constraint_name,
                            indexes.relname as supporting_index_name,
                            case
                                when r.contype = 'c' then 'CHECK'
                                when r.contype = 'f' then 'FOREIGN KEY'
                                when r.contype = 'p' then 'PRIMARY KEY'
                                when r.contype = 'u' then 'UNIQUE'
                                else 'OTHER'
                            end as constraint_type,
                            case when r.contype = 'c' then pg_catalog.pg_get_expr(r.conbin, r.conrelid, true) end as check_expression,
                            referenced_schemas.nspname as referenced_schema_name,
                            referenced_tables.relname as referenced_table_name,
                            array_to_string(r.conkey, ',') as column_ordinals_csv,
                            array_to_string(r.confkey, ',') as referenced_column_ordinals_csv,
                            case
                                when r.confdeltype = 'a' then 'NO ACTION'
                                when r.confdeltype = 'r' then 'RESTRICT'
                                when r.confdeltype = 'c' then 'CASCADE'
                                when r.confdeltype = 'n' then 'SET NULL'
                                when r.confdeltype = 'd' then 'SET DEFAULT'
                                else null
                            end as delete_rule,
                            case
                                when r.confupdtype = 'a' then 'NO ACTION'
                                when r.confupdtype = 'r' then 'RESTRICT'
                                when r.confupdtype = 'c' then 'CASCADE'
                                when r.confupdtype = 'n' then 'SET NULL'
                                when r.confupdtype = 'd' then 'SET DEFAULT'
                                else null
                            end as update_rule,
                            r.contype = 'u' and pg_catalog.pg_get_constraintdef(r.oid) like 'UNIQUE NULLS NOT DISTINCT %' as has_one_null
                        from pg_catalog.pg_constraint r
                            join pg_catalog.pg_namespace AS schemas ON r.connamespace = schemas.oid
                            join pg_class as tables on r.conrelid = tables.oid
                            left outer join pg_class as indexes on r.conindid = indexes.oid
                            left outer join pg_class as referenced_tables on r.confrelid = referenced_tables.oid
                            left outer join pg_catalog.pg_namespace as referenced_schemas on referenced_tables.relnamespace = referenced_schemas.oid
                        where
                            schemas.nspname not like 'pg\_%'
                            and schemas.nspname != 'information_schema'
                            and r.contype in ('c', 'f', 'p', 'u')
                            and lower(schemas.nspname) = @schemaName
                            {(
                string.IsNullOrWhiteSpace(where) ? null : " AND lower(tables.relname) LIKE @where ESCAPE '!'"
            )}
                        order by schema_name, table_name, constraint_type, constraint_name

            """;
        var constraintResults = await QueryAsync<(
            string schema_name,
            string table_name,
            string constraint_name,
            string supporting_index_name,
            /* CHECK, UNIQUE, FOREIGN KEY, PRIMARY KEY */
            string constraint_type,
            string? check_expression,
            string referenced_schema_name,
            string referenced_table_name,
            string? column_ordinals_csv,
            string referenced_column_ordinals_csv,
            string delete_rule,
            string update_rule,
            bool has_one_null
        )>(db, constraintsSql, new { schemaName, where }, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        var referencedTableNames = constraintResults
            .Where(c => c.constraint_type == "FOREIGN KEY")
            .Select(c => c.referenced_table_name.ToLowerInvariant())
            .Distinct()
            .ToArray();
        // A foreign key can reference a table in another schema.
        var referencedSchemaNames = constraintResults
            .Where(c => c.constraint_type == "FOREIGN KEY")
            .Select(c => c.referenced_schema_name.ToLowerInvariant())
            .Distinct()
            .ToArray();
        var referencedColumnsSql = """

                        SELECT
                            schemas.nspname as schema_name,
                            tables.relname as table_name,
                            columns.attname as column_name,
                            columns.attnum as column_ordinal
                        FROM pg_catalog.pg_attribute AS columns
                            JOIN pg_catalog.pg_class AS tables ON columns.attrelid = tables.oid and tables.relkind IN ('r', 'p') and tables.relpersistence = 'p'
                            JOIN pg_catalog.pg_namespace AS schemas ON tables.relnamespace = schemas.oid
                        where
                            schemas.nspname not like 'pg\_%' and schemas.nspname != 'information_schema' and columns.attnum > 0 and not columns.attisdropped
                            AND lower(schemas.nspname) = ANY (@referencedSchemaNames)
                            AND lower(tables.relname) = ANY (@referencedTableNames)
                        order by schema_name, table_name, column_ordinal;

            """;
        var referencedColumnsResults =
            referencedTableNames.Length == 0
                ? []
                : await QueryAsync<(string schema_name, string table_name, string column_name, int column_ordinal)>(
                        db,
                        referencedColumnsSql,
                        new { referencedSchemaNames, referencedTableNames },
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);

        var tables = new List<DmTable>();

        foreach (var tableColumnResults in columnResults.GroupBy(r => new { r.schema_name, r.table_name }))
        {
            schemaName = tableColumnResults.Key.schema_name;
            var tableName = tableColumnResults.Key.table_name;
            // Two tables can have names that differ only in case
            var tableConstraintResults = constraintResults
                .Where(t =>
                    t.schema_name.Equals(schemaName, StringComparison.Ordinal)
                    && t.table_name.Equals(tableName, StringComparison.Ordinal)
                )
                .ToArray();

            var tableForeignKeyConstraints = tableConstraintResults
                .Where(t => t.constraint_type.Equals("FOREIGN KEY", StringComparison.OrdinalIgnoreCase))
                .Select(row =>
                {
                    var sourceColumns = row
                        .column_ordinals_csv!.Split(',')
                        .Select(r =>
                        {
                            return new DmOrderedColumn(
                                tableColumnResults.First(c => c.column_ordinal == int.Parse(r)).column_name
                            );
                        })
                        .ToArray();
                    var referencedColumns = row
                        .referenced_column_ordinals_csv.Split(',')
                        .Select(r =>
                        {
                            return new DmOrderedColumn(
                                referencedColumnsResults
                                    .First(c =>
                                        c.schema_name.Equals(
                                            row.referenced_schema_name,
                                            StringComparison.Ordinal
                                        )
                                        && c.table_name.Equals(
                                            row.referenced_table_name,
                                            StringComparison.Ordinal
                                        )
                                        && c.column_ordinal == int.Parse(r)
                                    )
                                    .column_name
                            );
                        })
                        .ToArray();
                    return new DmForeignKeyConstraint(
                        row.schema_name,
                        row.table_name,
                        row.constraint_name,
                        sourceColumns,
                        row.referenced_table_name,
                        referencedColumns,
                        row.delete_rule.ToForeignKeyAction(),
                        row.update_rule.ToForeignKeyAction(),
                        OtherSchemaOrNull(row.schema_name, row.referenced_schema_name)
                    );
                })
                .ToArray();

            var tableCheckConstraints = tableConstraintResults
                .Where(t => t.constraint_type.Equals("CHECK", StringComparison.OrdinalIgnoreCase))
                .Select(c =>
                {
                    // A check does not have to use a column
                    var columns = (c.column_ordinals_csv ?? string.Empty)
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(r =>
                        {
                            return tableColumnResults.First(tcr => tcr.column_ordinal == int.Parse(r)).column_name;
                        })
                        .ToArray();
                    return new DmCheckConstraint(
                        c.schema_name,
                        c.table_name,
                        columns.Length == 1 ? columns[0] : null,
                        c.constraint_name,
                        c.check_expression!
                    );
                })
                .ToArray();

            var tableDefaultConstraints = tableColumnResults
                // ignore default values that are sequences (from SERIAL columns), and the expressions of generated columns
                .Where(t => t.generated.Length == 0)
                .Where(t => !string.IsNullOrWhiteSpace(t.column_default) && !IsSerial(t.is_serial, t.column_default))
                .Select(c =>
                {
                    return new DmDefaultConstraint(
                        c.schema_name,
                        c.table_name,
                        c.column_name,
                        $"df_{c.table_name}_{c.column_name}",
                        c.column_default
                    );
                })
                .ToArray();

            var tablePrimaryKeyConstraint = tableConstraintResults
                .Where(t => t.constraint_type.Equals("PRIMARY KEY", StringComparison.OrdinalIgnoreCase))
                .Select(row =>
                {
                    var columns = row
                        .column_ordinals_csv!.Split(',')
                        .Select(r =>
                        {
                            return new DmOrderedColumn(
                                tableColumnResults.First(c => c.column_ordinal == int.Parse(r)).column_name
                            );
                        })
                        .ToArray();
                    return new DmPrimaryKeyConstraint(row.schema_name, row.table_name, row.constraint_name, columns);
                })
                .FirstOrDefault();

            var tableUniqueConstraints = tableConstraintResults
                .Where(t => t.constraint_type.Equals("UNIQUE", StringComparison.OrdinalIgnoreCase))
                .Select(row =>
                {
                    var columns = row
                        .column_ordinals_csv!.Split(',')
                        .Select(r =>
                        {
                            return new DmOrderedColumn(
                                tableColumnResults.First(c => c.column_ordinal == int.Parse(r)).column_name
                            );
                        })
                        .ToArray();
                    return new DmUniqueConstraint(row.schema_name, row.table_name, row.constraint_name, columns)
                    {
                        HasOneNull = row.has_one_null,
                    };
                })
                .ToArray();

            var tableIndexes = indexes
                .Where(i =>
                    (i.SchemaName ?? string.Empty).Equals(schemaName, StringComparison.Ordinal)
                    && i.TableName.Equals(tableName, StringComparison.Ordinal)
                )
                .ToArray();

            var columns = new List<DmColumn>();
            foreach (var tableColumn in tableColumnResults)
            {
                var columnIsUniqueViaUniqueConstraintOrIndex =
                    tableUniqueConstraints.Any(c =>
                        c.Columns.Count == 1
                        && c.Columns.Any(col =>
                            col.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    || tableIndexes.Any(i =>
                        i is { IsUnique: true, Condition: null, Columns.Count: 1 }
                        && i.Columns.Any(c =>
                            c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                    );

                var columnIsPartOfIndex = tableIndexes.Any(i =>
                    i.Columns.Any(c => c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase))
                );

                var foreignKeyConstraint = tableForeignKeyConstraints.FirstOrDefault(c =>
                    c.SourceColumns.Any(scol =>
                        scol.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                    )
                );

                var foreignKeyColumnIndex = foreignKeyConstraint
                    ?.SourceColumns.Select((scol, i) => new { c = scol, i })
                    .FirstOrDefault(c =>
                        c.c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                    )
                    ?.i;

                // An enum is read as text, and a domain as the type it is based on
                var dotnetTypeDescriptor = GetDotnetTypeOfStoredColumn(
                    tableColumn.base_data_type
                        ?? (
                            !string.IsNullOrWhiteSpace(tableColumn.data_type_ext)
                            && tableColumn.data_type.Length < tableColumn.data_type_ext.Length
                                ? tableColumn.data_type_ext
                                : tableColumn.data_type
                        )
                );

                var isUnicode =
                    dotnetTypeDescriptor.IsUnicode == true
                    || tableColumn.data_type.StartsWith("nvarchar", StringComparison.OrdinalIgnoreCase)
                    || tableColumn.data_type.StartsWith("nchar", StringComparison.OrdinalIgnoreCase)
                    || tableColumn.data_type.StartsWith("ntext", StringComparison.OrdinalIgnoreCase);

                // Normalize PostgreSQL TEXT type (unlimited) to -1
                int? normalizedLength = dotnetTypeDescriptor.Length;
                if (
                    normalizedLength == null
                    && tableColumn.data_type.Equals("text", StringComparison.OrdinalIgnoreCase)
                )
                {
                    normalizedLength = -1;
                }

                // PostgreSQL stores a serial column as an integer with a sequence that belongs to it
                var dataType = tableColumn.data_type_ext ?? tableColumn.data_type;
                if (IsSerial(tableColumn.is_serial, tableColumn.column_default))
                {
                    dataType = tableColumn.data_type switch
                    {
                        "int2" => PostgreSqlTypes.sql_smallserial,
                        "int8" => PostgreSqlTypes.sql_bigserial,
                        _ => PostgreSqlTypes.sql_serial,
                    };
                }

                var column = new DmColumn(
                    tableColumn.schema_name,
                    tableColumn.table_name,
                    tableColumn.column_name,
                    dotnetTypeDescriptor.DotnetType,
                    new Dictionary<DbProviderType, string>
                    {
                        { ProviderType, dataType },
                    },
                    normalizedLength,
                    dotnetTypeDescriptor.Precision,
                    dotnetTypeDescriptor.Scale,
                    tableColumn.is_nullable,
                    tablePrimaryKeyConstraint != null
                        && tablePrimaryKeyConstraint.Columns.Any(c =>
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
                    checkExpression: tableCheckConstraints
                        .FirstOrDefault(c =>
                            !string.IsNullOrWhiteSpace(c.ColumnName)
                            && c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Expression,
                    defaultExpression: tableDefaultConstraints
                        .FirstOrDefault(c =>
                            !string.IsNullOrWhiteSpace(c.ColumnName)
                            && c.ColumnName.Equals(tableColumn.column_name, StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Expression,
                    referencedSchemaName: foreignKeyConstraint?.ReferencedSchemaName,
                    generatedExpression: tableColumn.generated.Length > 0
                        ? SqlExpressionText.StripParentheses(tableColumn.column_default)
                        : null,
                    isStored: tableColumn.generated == "s"
                );
                column.Comment = tableColumn.column_comment;
                column.StoredCollation = tableColumn.full_collation_name;
                if (tableColumn.is_default_collation == false)
                {
                    column.SetCollation(
                        ProviderType,
                        tableColumn.is_visible_collation == true
                            ? tableColumn.collation_name!
                            : tableColumn.full_collation_name!
                    );
                }

                // Apply standardized auto-increment detection
                column.IsAutoIncrement = DetermineIsAutoIncrement(
                    column,
                    tableColumn.is_identity,
                    dataType
                );
                if (column.IsAutoIncrement)
                {
                    SetStoredAutoIncrement(column, tableColumn.sequence_start, tableColumn.sequence_step);
                }

                columns.Add(column);
            }

            var table = new DmTable(
                schemaName,
                tableName,
                [.. columns],
                tablePrimaryKeyConstraint,
                tableCheckConstraints,
                tableDefaultConstraints,
                tableUniqueConstraints,
                tableForeignKeyConstraints,
                tableIndexes
            );
            var tableComment = tableColumnResults.First().table_comment;
            table.Comment = string.IsNullOrEmpty(tableComment) ? null : tableComment;
            tables.Add(table);
        }

        return tables;
    }

    /// <summary>
    /// Retrieves a list of indexes and their metadata from the PostgreSQL database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name to filter indexes.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of <see cref="DmIndex"/> objects representing the indexes and their metadata.</returns>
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

        List<string> filters =
        [
            "schemas.nspname NOT LIKE 'pg\\_%' AND schemas.nspname != 'information_schema'",
            // PostgreSQL creates an index for primary key and unique constraints, which are read as constraints
            "NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = i.indexrelid AND c.contype IN ('p', 'u', 'x'))",
        ];
        if (whereSchemaLike is not null)
        {
            filters.Add("lower(schemas.nspname) LIKE @whereSchemaLike ESCAPE '!'");
        }

        if (whereTableLike is not null)
        {
            filters.Add("lower(tables.relname) LIKE @whereTableLike ESCAPE '!'");
        }

        if (whereIndexLike is not null)
        {
            filters.Add("lower(indexes.relname) LIKE @whereIndexLike ESCAPE '!'");
        }

        return await ReadIndexesAsync(
                db,
                SqlGetIndexes(string.Join(" AND ", filters)),
                new
                {
                    whereSchemaLike,
                    whereTableLike,
                    whereIndexLike,
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    private static bool IsSerial(bool ownsSequence, string? defaultExpression) =>
        ownsSequence && defaultExpression?.StartsWith("nextval(", StringComparison.OrdinalIgnoreCase) == true;
}
