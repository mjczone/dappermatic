using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// Reads the model of a table from its CREATE TABLE statement.
/// </summary>
internal static class SqliteSqlParser
{
    // The collation of a column without a COLLATE clause
    private const string BinaryCollation = "BINARY";

    /// <summary>
    /// Parses a CREATE TABLE statement to extract the table schema.
    /// </summary>
    /// <param name="createTableSql">The CREATE TABLE statement to parse.</param>
    /// <param name="getDotnetType">Gets the .NET type of a SQL type.</param>
    /// <returns>The table schema.</returns>
    /// <remarks>See: https://www.sqlite.org/lang_createtable.html.</remarks>
    public static DmTable ParseCreateTableStatement(
        string createTableSql,
        Func<string, DotnetTypeDescriptor> getDotnetType
    )
    {
        var definition = SqliteTableDefinition.Parse(createTableSql);
        var table = new DmTable(null, definition.TableName);

        foreach (var item in definition.Items)
        {
            if (item.ColumnName is not null)
            {
                table.Columns.Add(ParseColumn(definition.TableName, item, getDotnetType));
            }
        }

        foreach (var (item, clause) in definition.GetClauses())
        {
            var column = table.Columns.Find(c => c.ColumnName == item.ColumnName);
            switch (clause.Type)
            {
                case SqliteClauseType.NotNull when column is not null:
                    column.IsNullable = false;
                    break;
                case SqliteClauseType.PrimaryKey:
                    AddPrimaryKey(table, column, clause);
                    break;
                case SqliteClauseType.Unique:
                    AddUniqueConstraint(table, column, clause);
                    break;
                case SqliteClauseType.Check:
                    AddCheckConstraint(table, column, clause);
                    break;
                case SqliteClauseType.Default when column is not null:
                    AddDefaultConstraint(table, column, clause);
                    break;
                case SqliteClauseType.Generated when column is not null:
                    column.GeneratedExpression = StripParentheses(clause.Expression);
                    column.IsStored = clause.IsStored;
                    break;
                case SqliteClauseType.Collate when column is not null && clause.Collation is { } collation:
                    column.StoredCollation = collation;
                    column.Collations.Clear();
                    if (!collation.Equals(BinaryCollation, StringComparison.OrdinalIgnoreCase))
                    {
                        column.SetCollation(DbProviderType.Sqlite, collation);
                    }

                    break;
                case SqliteClauseType.ForeignKey:
                    AddForeignKeyConstraint(table, column, clause);
                    break;
            }
        }

        return table;
    }

    private static DmColumn ParseColumn(
        string tableName,
        SqliteTableItem item,
        Func<string, DotnetTypeDescriptor> getDotnetType
    )
    {
        var columnType = item.GetColumnType(out var arguments);
        if (columnType.Length == 0)
        {
            // SQLite stores a value in a column without a type as it is
            columnType = SqliteTypes.sql_blob;
        }

        // One number is a length, and two are a precision and a scale
        int? length = arguments.Length == 1 ? arguments[0] : null;
        int? precision = arguments.Length == 2 ? arguments[0] : null;
        int? scale = arguments.Length == 2 ? arguments[1] : null;
        var fullColumnType = arguments.Length is 1 or 2 ? $"{columnType}({string.Join(',', arguments)})" : columnType;

        // Normalize SQLite TEXT/VARCHAR/NVARCHAR without length to -1
        if (
            arguments.Length == 0
            && (
                columnType.Equals("text", StringComparison.OrdinalIgnoreCase)
                || columnType.Equals("varchar", StringComparison.OrdinalIgnoreCase)
                || columnType.Equals("nvarchar", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            length = -1;
        }

        return new DmColumn(
            null,
            tableName,
            item.ColumnName!,
            getDotnetType(columnType).DotnetType,
            new Dictionary<DbProviderType, string> { { DbProviderType.Sqlite, fullColumnType } },
            length,
            precision,
            scale
        )
        {
            // SQLite allows nulls unless the column says NOT NULL
            IsNullable = true,
            StoredCollation = BinaryCollation,
        };
    }

    private static void AddPrimaryKey(DmTable table, DmColumn? column, SqliteClause clause)
    {
        DmOrderedColumn[] columns = column is null
            ? clause.Columns
            :
            [
                new DmOrderedColumn(
                    column.ColumnName,
                    clause.IsDescending ? DmColumnOrder.Descending : DmColumnOrder.Ascending
                ),
            ];
        table.PrimaryKeyConstraint = new DmPrimaryKeyConstraint(null, table.TableName, clause.ConstraintName!, columns);
        foreach (var keyColumn in columns.Select(c => FindColumn(table, c)).OfType<DmColumn>())
        {
            keyColumn.IsPrimaryKey = true;
            keyColumn.IsAutoIncrement = clause.IsAutoIncrement;
        }
    }

    private static void AddUniqueConstraint(DmTable table, DmColumn? column, SqliteClause clause)
    {
        DmOrderedColumn[] columns = column is null ? clause.Columns : [new DmOrderedColumn(column.ColumnName)];
        table.UniqueConstraints.Add(new DmUniqueConstraint(null, table.TableName, clause.ConstraintName!, columns));
        if (columns.Length == 1 && FindColumn(table, columns[0]) is { } uniqueColumn)
        {
            uniqueColumn.IsUnique = true;
        }
    }

    private static void AddCheckConstraint(DmTable table, DmColumn? column, SqliteClause clause)
    {
        var expression = StripParentheses(clause.Expression);
        if (string.IsNullOrWhiteSpace(expression))
        {
            return;
        }

        if (column is not null)
        {
            column.CheckExpression = expression;
        }

        table.CheckConstraints.Add(
            new DmCheckConstraint(null, table.TableName, column?.ColumnName, clause.ConstraintName!, expression)
        );
    }

    private static void AddDefaultConstraint(DmTable table, DmColumn column, SqliteClause clause)
    {
        var expression = StripParentheses(clause.Expression);
        if (string.IsNullOrWhiteSpace(expression))
        {
            return;
        }

        column.DefaultExpression = expression;
        table.DefaultConstraints.Add(
            new DmDefaultConstraint(null, table.TableName, column.ColumnName, clause.ConstraintName!, expression)
        );
    }

    private static void AddForeignKeyConstraint(DmTable table, DmColumn? column, SqliteClause clause)
    {
        if (column is not null)
        {
            column.IsForeignKey = true;
        }

        DmOrderedColumn[] columns = column is null ? clause.Columns : [new DmOrderedColumn(column.ColumnName)];

        // TODO: sqlite doesn't require the referenced column name, but we will for now in our library
        if (columns.Length == 0 || clause.ReferencedTableName is null || clause.ReferencedColumns.Length == 0)
        {
            return;
        }

        var foreignKey = new DmForeignKeyConstraint(
            null,
            table.TableName,
            clause.ConstraintName!,
            columns,
            clause.ReferencedTableName,
            clause.ReferencedColumns
        );
        foreignKey.OnDelete = clause.OnDelete ?? foreignKey.OnDelete;
        foreignKey.OnUpdate = clause.OnUpdate ?? foreignKey.OnUpdate;
        table.ForeignKeyConstraints.Add(foreignKey);

        if (columns.Length == 1 && FindColumn(table, columns[0]) is { } sourceColumn)
        {
            sourceColumn.IsForeignKey = true;
            sourceColumn.ReferencedTableName = foreignKey.ReferencedTableName;
            sourceColumn.ReferencedColumnName = foreignKey.ReferencedColumns[0].ColumnName;
            sourceColumn.OnDelete = foreignKey.OnDelete;
            sourceColumn.OnUpdate = foreignKey.OnUpdate;
        }
    }

    private static DmColumn? FindColumn(DmTable table, DmOrderedColumn column) =>
        table.Columns.Find(c => c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase));

    // Removes the parentheses around a whole expression, but not those of (a) + (b)
    private static string? StripParentheses(string? expression)
    {
        while (expression is not null)
        {
            var tokens = SqliteToken.Split(expression);
            if (tokens.Count != 1 || !tokens[0].IsGroup)
            {
                break;
            }

            expression = tokens[0].Text[1..^1].Trim();
        }

        return expression;
    }
}
