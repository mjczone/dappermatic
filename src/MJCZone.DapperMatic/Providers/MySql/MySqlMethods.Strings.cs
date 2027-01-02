using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;
using MJCZone.DapperMatic.Security;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    #region Schema Strings
    #endregion // Schema Strings

    #region Table Strings

    /// <summary>
    /// Generates the SQL string for inline column name and type.
    /// </summary>
    /// <param name="column">The column definition.</param>
    /// <param name="dbVersion">The database version.</param>
    /// <returns>The SQL string for inline column name and type.</returns>
    protected override string SqlInlineColumnNameAndType(DmColumn column, Version dbVersion)
    {
        var nameAndType = base.SqlInlineColumnNameAndType(column, dbVersion);

        // A collation belongs to a character set, so it says both
        if (
            column.GetCollation(ProviderType) is not null
            || (
                !nameAndType.Contains(" varchar", StringComparison.OrdinalIgnoreCase)
                && !nameAndType.Contains(" text", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return nameAndType;
        }

        var doNotAddUtf8Mb4 =
            dbVersion < new Version(5, 5, 3)
            // do not include MariaDb here
            || dbVersion.Major == 10
            || dbVersion.Major == 11;
        // || (dbVersion.Major == 10 && dbVersion < new Version(10, 5, 25));

        if (!doNotAddUtf8Mb4 && column.IsUnicode == true)
        {
            // make it unicode by default
            nameAndType += $" CHARACTER SET utf8mb4 COLLATE {DefaultCollation}";
        }

        return nameAndType;
    }

    /// <summary>
    /// Generates the SQL string for inline primary key column constraint.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column definition.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columnType">The already-resolved SQL data type for the column.</param>
    /// <param name="useTableConstraint">Indicates whether to use table constraint.</param>
    /// <returns>The SQL string for inline primary key column constraint.</returns>
    protected override string SqlInlinePrimaryKeyColumnConstraint(
        DmTable table,
        DmColumn column,
        string constraintName,
        string columnType,
        out bool useTableConstraint
    )
    {
        useTableConstraint = true;
        return column.IsAutoIncrement ? "AUTO_INCREMENT" : string.Empty;

        // the following code doesn't work because MySQL doesn't allow named constraints in the column definition
        // return $"CONSTRAINT {NormalizeName(constraintName)} {(column.IsAutoIncrement ? $"{SqlInlinePrimaryKeyAutoIncrementColumnConstraint(column, columnType)} " : string.Empty)}PRIMARY KEY".Trim();
    }

    /// <summary>
    /// Generates the SQL string for inline primary key auto-increment column constraint.
    /// </summary>
    /// <param name="column">The column definition.</param>
    /// <param name="columnType">The already-resolved SQL data type for the column.</param>
    /// <returns>The SQL string for inline primary key auto-increment column constraint.</returns>
    protected override string SqlInlinePrimaryKeyAutoIncrementColumnConstraint(DmColumn column, string columnType)
    {
        return "AUTO_INCREMENT";
    }

    /// <inheritdoc/>
    protected override string SqlInlineAutoIncrement(DmColumn column, string columnType) => string.Empty;

    /// <inheritdoc/>
    /// <remarks>MySQL gives existing rows their numbers in this statement, so it has the first number too.</remarks>
    protected override string SqlAddColumnWithKeys(DmColumn column, string columnDefinition, DmTable tableConstraints)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(columnDefinition);
        ArgumentNullException.ThrowIfNull(tableConstraints);
        var sql = base.SqlAddColumnWithKeys(column, columnDefinition, tableConstraints);
        if (!column.IsAutoIncrement)
        {
            return sql;
        }

        string key;
        if (tableConstraints.PrimaryKeyConstraint is { } primaryKey && StartsWith(primaryKey.Columns, column))
        {
            key = SqlInlinePrimaryKeyTableConstraint(tableConstraints, primaryKey);
        }
        else if (tableConstraints.UniqueConstraints.Find(c => StartsWith(c.Columns, column)) is { } unique)
        {
            key = SqlInlineUniqueTableConstraint(tableConstraints, unique, supportsOrderedKeysInConstraints: false);
        }
        else
        {
            var index = tableConstraints.Indexes.First(i => StartsWith(i.Columns, column));
            key =
                $"{(index.IsUnique ? "UNIQUE " : string.Empty)}INDEX {QuoteName(index.IndexName)} {SqlIndexDefinition(index)}";
        }

        // A primary key of one column brings AUTO_INCREMENT along
        var clause = MaskQuotedAndParenthesised(columnDefinition).Contains("AUTO_INCREMENT", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : " AUTO_INCREMENT";
        var start = column.AutoIncrementStart is { } first
            ? FormattableString.Invariant($", AUTO_INCREMENT = {first}")
            : string.Empty;
        return $"{sql}{clause}, ADD {key}{start}";
    }

    /// <summary>
    /// Generates an SQL statement that drops a column with the keys and indexes that use it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="indexNames">The names of the indexes and unique constraints.</param>
    /// <param name="hasPrimaryKey">Whether the primary key has the column.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropColumnWithKeys(
        string? schemaName,
        string tableName,
        string columnName,
        IEnumerable<string> indexNames,
        bool hasPrimaryKey
    )
    {
        List<string> changes = [.. indexNames.Select(name => $"DROP INDEX {QuoteStoredName(name)}")];
        if (hasPrimaryKey)
        {
            changes.Add("DROP PRIMARY KEY");
        }

        changes.Add($"DROP COLUMN {QuoteStoredName(columnName)}");
        return SqlAlterTable(schemaName, tableName, changes);
    }

    /// <summary>
    /// Generates an SQL statement that sets the next number of the auto-incremented column of a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="next">The number.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlSetNextAutoIncrement(string? schemaName, string tableName, long next)
    {
        return FormattableString.Invariant(
            $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} AUTO_INCREMENT = {next}"
        );
    }

    /// <summary>
    /// Generates the SQL string for inline default column constraint.
    /// </summary>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="defaultExpression">The default expression.</param>
    /// <returns>The SQL string for inline default column constraint.</returns>
    protected override string SqlInlineDefaultColumnConstraint(string constraintName, string defaultExpression)
    {
        SqlExpressionValidator.ValidateDefaultExpression(defaultExpression, nameof(defaultExpression));

        defaultExpression = defaultExpression.Trim();
        var addParentheses =
            defaultExpression.Contains(' ', StringComparison.OrdinalIgnoreCase)
            && !(defaultExpression.StartsWith('(') && defaultExpression.EndsWith(')'))
            && !(defaultExpression.StartsWith('"') && defaultExpression.EndsWith('"'))
            && !(defaultExpression.StartsWith('\'') && defaultExpression.EndsWith('\''));

        return $"DEFAULT {(addParentheses ? $"({defaultExpression})" : defaultExpression)}";
    }

    /// <summary>
    /// Generates the SQL string for inline check column constraint.
    /// </summary>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="checkExpression">The check expression.</param>
    /// <param name="useTableConstraint">Indicates whether to use table constraint.</param>
    /// <returns>The SQL string for inline check column constraint.</returns>
    protected override string SqlInlineCheckColumnConstraint(
        string constraintName,
        string checkExpression,
        out bool useTableConstraint
    )
    {
        useTableConstraint = true;
        return string.Empty;
    }

    /// <summary>
    /// Generates the SQL string for inline unique column constraint.
    /// </summary>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="useTableConstraint">Indicates whether to use table constraint.</param>
    /// <returns>The SQL string for inline unique column constraint.</returns>
    protected override string SqlInlineUniqueColumnConstraint(string constraintName, out bool useTableConstraint)
    {
        useTableConstraint = true;
        return string.Empty;
    }

    /// <summary>
    /// Generates the SQL string for inline foreign key column constraint.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="referencedTableName">The referenced table name.</param>
    /// <param name="referencedColumn">The referenced column.</param>
    /// <param name="onDelete">The action on delete.</param>
    /// <param name="onUpdate">The action on update.</param>
    /// <param name="useTableConstraint">Indicates whether to use table constraint.</param>
    /// <returns>The SQL string for inline foreign key column constraint.</returns>
    protected override string SqlInlineForeignKeyColumnConstraint(
        string? schemaName,
        string constraintName,
        string referencedTableName,
        DmOrderedColumn referencedColumn,
        DmForeignKeyAction? onDelete,
        DmForeignKeyAction? onUpdate,
        out bool useTableConstraint
    )
    {
        useTableConstraint = true;
        return string.Empty;
    }

    /// <summary>
    /// Generates the SQL string to check if a table exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL string and parameters to check if a table exists.</returns>
    protected override (string sql, object parameters) SqlDoesTableExist(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'BASE TABLE'
                and TABLE_SCHEMA = DATABASE()
                and TABLE_NAME = @tableName
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), tableName = NormalizeName(tableName) });
    }

    /// <summary>
    /// Generates the SQL string to get table names.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <returns>The SQL string and parameters to get table names.</returns>
    protected override (string sql, object parameters) SqlGetTableNames(
        string? schemaName,
        string? tableNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(tableNameFilter) ? string.Empty : ToLikeString(tableNameFilter);

        var sql = $"""
            SELECT TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE
                TABLE_TYPE = 'BASE TABLE'
                AND TABLE_SCHEMA = DATABASE()
                {(string.IsNullOrWhiteSpace(where) ? null : " AND TABLE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY TABLE_NAME
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <inheritdoc/>
    protected override string SqlCreateTableOptions()
    {
        return $" DEFAULT CHARACTER SET utf8mb4 COLLATE `{DefaultCollation}` ENGINE = InnoDB";
    }

    /// <summary>
    /// Generates an SQL query for the statement that would create a table, as MySQL writes it.
    /// </summary>
    /// <param name="tableName">The table name, already normalized.</param>
    /// <returns>The SQL query.</returns>
    protected virtual string SqlShowCreateTable(string tableName)
    {
        return $"SHOW CREATE TABLE {GetQuotedIdentifier(tableName)}";
    }

    #endregion // Table Strings

    #region Column Strings

    /// <summary>
    /// Generates an SQL statement to rename a column together with the check constraints and indexes that use it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The current name of the column.</param>
    /// <param name="newColumnName">The new name of the column.</param>
    /// <param name="checks">The check constraints that use the column, with their current expressions in parentheses.</param>
    /// <param name="indexes">The indexes that use the column in an expression.</param>
    /// <returns>The SQL statement.</returns>
    /// <remarks>
    /// MySQL refuses to rename a column that a check constraint or the expression of an index uses. MySQL writes the names of columns in an expression
    /// between backquotes, so the column is found, and replaced, as <c>`name`</c>.
    /// </remarks>
    protected virtual string SqlRenameColumn(
        string? schemaName,
        string tableName,
        string columnName,
        string newColumnName,
        IReadOnlyCollection<(string Name, string Clause)> checks,
        IReadOnlyCollection<DmIndex> indexes
    )
    {
        string Rename(string expression) =>
            expression.Replace(QuoteStoredName(columnName), QuoteStoredName(newColumnName), StringComparison.OrdinalIgnoreCase);

        DmOrderedColumn RenameKey(DmOrderedColumn key) =>
            key.Expression is not null ? DmOrderedColumn.FromExpression(Rename(key.Expression), key.Order)
            : key.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
                ? new DmOrderedColumn(newColumnName, key.Order)
            : key;

        var clauses = new List<string>();
        clauses.AddRange(indexes.Select(i => $"DROP INDEX {QuoteStoredName(i.IndexName)}"));
        clauses.AddRange(checks.Select(c => $"DROP CHECK {GetQuotedIdentifier(c.Name)}"));
        clauses.Add($"RENAME COLUMN {GetQuotedIdentifier(columnName)} TO {GetQuotedIdentifier(newColumnName)}");
        clauses.AddRange(
            checks.Select(c =>
                $"ADD CONSTRAINT {GetQuotedIdentifier(c.Name)} CHECK {Rename(c.Clause)}"
            )
        );
        clauses.AddRange(
            indexes.Select(i =>
                $"ADD {SqlIndexKind(i)} {QuoteStoredName(i.IndexName)} "
                + SqlIndexDefinition(i.With([.. i.Columns.Select(RenameKey)], [], null))
            )
        );

        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} {string.Join(", ", clauses)}";
    }

    /// <summary>
    /// Generates an SQL statement to rename a column on MySQL 5.7, which has to restate its definition.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The current name of the column.</param>
    /// <param name="newColumnName">The new name of the column.</param>
    /// <param name="columnDefinition">The definition of the column, without its name.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlChangeColumn(
        string? schemaName,
        string tableName,
        string columnName,
        string newColumnName,
        string columnDefinition
    )
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} CHANGE {GetQuotedIdentifier(columnName)} {GetQuotedIdentifier(newColumnName)} {columnDefinition}";
    }

    /// <summary>
    /// Generates an SQL statement to replace the definition of a column.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="columnDefinition">The whole new definition, without the name. What it leaves out is lost.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlModifyColumn(
        string? schemaName,
        string tableName,
        string columnName,
        string columnDefinition
    )
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} MODIFY COLUMN {GetQuotedIdentifier(columnName)} {columnDefinition}";
    }

    /// <summary>
    /// Generates an SQL statement that drops a generated column and adds it again in the same place, with the indexes that
    /// use it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="columnDefinition">The new definition, without the column name.</param>
    /// <param name="previousColumnName">The column before it, or null if it is the first one.</param>
    /// <param name="indexes">The indexes that use the column.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlReplaceGeneratedColumn(
        string? schemaName,
        string tableName,
        string columnName,
        string columnDefinition,
        string? previousColumnName,
        IReadOnlyCollection<DmIndex> indexes
    )
    {
        var place = previousColumnName is null ? "FIRST" : $"AFTER {QuoteStoredName(previousColumnName)}";
        var clauses = new List<string>();
        clauses.AddRange(indexes.Select(i => $"DROP INDEX {QuoteStoredName(i.IndexName)}"));
        clauses.Add($"DROP COLUMN {QuoteStoredName(columnName)}");
        clauses.Add($"ADD COLUMN {QuoteStoredName(columnName)} {columnDefinition} {place}");
        clauses.AddRange(
            indexes.Select(i => $"ADD {SqlIndexKind(i)} {QuoteStoredName(i.IndexName)} {SqlIndexDefinition(i)}")
        );

        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} {string.Join(", ", clauses)}";
    }

    /// <summary>
    /// Generates an SQL statement that creates an empty temporary table with a generated column, so that MySQL rewrites its
    /// expression.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table with the columns that the expression can use.</param>
    /// <param name="columnName">The name of the generated column.</param>
    /// <param name="columnDefinition">Its definition, without the name.</param>
    /// <param name="otherColumnNames">The other columns of the table.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCreateColumnComparisonTable(
        string? schemaName,
        string tableName,
        string columnName,
        string columnDefinition,
        IEnumerable<string> otherColumnNames
    ) =>
        $"CREATE TEMPORARY TABLE {ColumnComparisonTable} ({QuoteStoredName(columnName)} {columnDefinition})"
        + $" SELECT {string.Join(", ", otherColumnNames.Select(QuoteStoredName))}"
        + $" FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)} LIMIT 0";

    /// <summary>
    /// Generates an SQL statement that drops the temporary table of <see cref="SqlCreateColumnComparisonTable"/>.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropColumnComparisonTable() =>
        $"DROP TEMPORARY TABLE IF EXISTS {ColumnComparisonTable}";

    /// <summary>
    /// Generates the clause with the comment of a table or a column.
    /// </summary>
    /// <param name="comment">The comment, or null for none.</param>
    /// <param name="escapesBackslashes">Whether a backslash in a text has to be escaped.</param>
    /// <returns>The clause.</returns>
    protected virtual string SqlComment(string? comment, bool escapesBackslashes)
    {
        var text = (comment ?? string.Empty).Replace("'", "''", StringComparison.Ordinal);
        return $"COMMENT '{(escapesBackslashes ? text.Replace("\\", "\\\\", StringComparison.Ordinal) : text)}'";
    }

    /// <summary>
    /// Generates an SQL statement that makes several changes to a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlAlterTable(string? schemaName, string tableName, IEnumerable<string> changes) =>
        $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} {string.Join(", ", changes)}";

    /// <summary>
    /// Generates an SQL query that gets the SQL mode of the connection.
    /// </summary>
    /// <returns>The SQL query.</returns>
    protected virtual string SqlGetSqlMode() => "SELECT @@sql_mode";

    #endregion // Column Strings

    #region Check Constraint Strings

    /// <summary>
    /// Generates an SQL statement to replace a check constraint with the same one under a new name.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The current name of the constraint.</param>
    /// <param name="newConstraintName">The new name of the constraint.</param>
    /// <param name="expression">The condition in parentheses, as SHOW CREATE TABLE writes it.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlRenameCheckConstraint(
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        string expression
    )
    {
        return $"""
            ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)}
                DROP CONSTRAINT {QuoteName(constraintName)},
                ADD CONSTRAINT {QuoteName(newConstraintName)} CHECK {expression}
            """;
    }

    #endregion // Check Constraint Strings

    #region Default Constraint Strings

    /// <summary>
    /// Generates the SQL string to add a default constraint to a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="expression">The default expression.</param>
    /// <returns>The SQL string to add a default constraint to a table.</returns>
    protected override string SqlAlterTableAddDefaultConstraint(
        string? schemaName,
        string tableName,
        string columnName,
        string constraintName,
        string expression
    )
    {
        var schemaQualifiedTableName = GetSchemaQualifiedIdentifierName(schemaName, tableName);

        var defaultExpression = expression.Trim();
        var addParentheses =
            defaultExpression.Contains(' ', StringComparison.OrdinalIgnoreCase)
            && !(defaultExpression.StartsWith('(') && defaultExpression.EndsWith(')'))
            && !(defaultExpression.StartsWith('"') && defaultExpression.EndsWith('"'))
            && !(defaultExpression.StartsWith('\'') && defaultExpression.EndsWith('\''));

        return $"""

                        ALTER TABLE {schemaQualifiedTableName}
                            ALTER COLUMN {QuoteName(columnName)} SET DEFAULT {(
                                addParentheses ? $"({defaultExpression})" : defaultExpression
                            )}
            """;
    }

    /// <summary>
    /// Generates the SQL string to drop a default constraint from a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <returns>The SQL string to drop a default constraint from a table.</returns>
    protected override string SqlDropDefaultConstraint(
        string? schemaName,
        string tableName,
        string columnName,
        string constraintName
    )
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} ALTER COLUMN {QuoteName(columnName)} DROP DEFAULT";
    }
    #endregion // Default Constraint Strings

    #region Primary Key Strings

    /// <summary>
    /// Generates the SQL string to drop a primary key constraint from a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <returns>The SQL string to drop a primary key constraint from a table.</returns>
    protected override string SqlDropPrimaryKeyConstraint(string? schemaName, string tableName, string constraintName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} DROP PRIMARY KEY";
    }
    #endregion // Primary Key Strings

    #region Unique Constraint Strings

    /// <summary>
    /// Generates the SQL string to drop a unique constraint from a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <returns>The SQL string to drop a unique constraint from a table.</returns>
    protected override string SqlDropUniqueConstraint(string? schemaName, string tableName, string constraintName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} DROP INDEX {QuoteName(constraintName)}";
    }
    #endregion // Unique Constraint Strings

    #region Foreign Key Constraint Strings

    /// <summary>
    /// Generates the SQL string to drop a foreign key constraint from a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <returns>The SQL string to drop a foreign key constraint from a table.</returns>
    protected override string SqlDropForeignKeyConstraint(string? schemaName, string tableName, string constraintName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} DROP FOREIGN KEY {QuoteName(constraintName)}";
    }

    /// <summary>
    /// Generates an SQL statement to replace a foreign key with the same one under a new name.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="foreignKey">The foreign key as it is in the database.</param>
    /// <param name="newConstraintName">The new name of the constraint.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlRenameForeignKeyConstraint(
        string? schemaName,
        string tableName,
        DmForeignKeyConstraint foreignKey,
        string newConstraintName
    )
    {
        // The foreign key may reference a table in another database, and has to keep doing so.
        var referencedTable = GetSchemaQualifiedIdentifierName(schemaName, foreignKey.ReferencedTableName);
        if (foreignKey.ReferencedSchemaName is { } database)
        {
            referencedTable = $"{QuoteStoredName(database)}.{referencedTable}";
        }

        var columns = string.Join(", ", foreignKey.SourceColumns.Select(c => QuoteName(c.ColumnName)));
        var referencedColumns = string.Join(", ", foreignKey.ReferencedColumns.Select(c => QuoteName(c.ColumnName)));

        return $"""
            ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)}
                DROP FOREIGN KEY {QuoteName(foreignKey.ConstraintName)},
                ADD CONSTRAINT {QuoteName(newConstraintName)}
                    FOREIGN KEY ({columns})
                    REFERENCES {referencedTable} ({referencedColumns})
                    ON DELETE {foreignKey.OnDelete.ToSql()}
                    ON UPDATE {foreignKey.OnUpdate.ToSql()}
            """;
    }

    #endregion // Foreign Key Constraint Strings

    #region Index Strings

    /// <summary>
    /// Generates an SQL statement to rename an index.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The current name of the index.</param>
    /// <param name="newIndexName">The new name of the index.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlRenameIndex(string? schemaName, string tableName, string indexName, string newIndexName)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} RENAME INDEX {QuoteName(indexName)} TO {QuoteName(newIndexName)}";
    }

    /// <summary>
    /// Generates an SQL statement to replace an index.
    /// </summary>
    /// <param name="index">The new index, which has the name of the old one.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlReplaceIndex(DmIndex index)
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(index.SchemaName, index.TableName)}"
            + $" DROP INDEX {QuoteName(index.IndexName)},"
            + $" ADD {SqlIndexKind(index)} {QuoteName(index.IndexName)} {SqlIndexDefinition(index)}";
    }

    /// <summary>
    /// Generates an SQL statement that puts an index in the place of another one, and gives it that name.
    /// </summary>
    /// <param name="index">The index to drop.</param>
    /// <param name="replacementName">The current name of the index that takes its place.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlSwapIndexes(DmIndex index, string replacementName)
    {
        ArgumentNullException.ThrowIfNull(index);
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(index.SchemaName, index.TableName)}"
            + $" DROP INDEX {QuoteName(index.IndexName)},"
            + $" RENAME INDEX {QuoteName(replacementName)} TO {QuoteName(index.IndexName)}";
    }

    /// <inheritdoc/>
    protected override string SqlCreateIndex(DmIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        return $"CREATE {SqlIndexKind(index)} {QuoteName(index.IndexName)}"
            + $" ON {GetSchemaQualifiedIdentifierName(index.SchemaName, index.TableName)} {SqlIndexDefinition(index)}";
    }

    /// <summary>
    /// Generates the words for the kind of an index, such as <c>FULLTEXT INDEX</c>.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The part of the statement.</returns>
    protected virtual string SqlIndexKind(DmIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        return (index as DmMySqlIndex)?.IndexType switch
        {
            DmMySqlIndexType.FullText => "FULLTEXT INDEX",
            DmMySqlIndexType.Spatial => "SPATIAL INDEX",
            DmMySqlIndexType.Vector => "VECTOR INDEX",
            _ => index.IsUnique ? "UNIQUE INDEX" : "INDEX",
        };
    }

    /// <inheritdoc/>
    protected override string SqlIndexDefinition(DmIndex index)
    {
        if (index is not DmMySqlIndex own)
        {
            return base.SqlIndexDefinition(index);
        }

        ValidateIndexExpressions(own);
        ValidateIndexFeatures(own);

        var keys = own.Columns.Select(
            (column, i) =>
                own.IndexType != DmMySqlIndexType.Default ? QuoteName(column.ColumnName)
                : own.PrefixLengths.ElementAtOrDefault(i) is > 0 and var length
                    ? string.Create(CultureInfo.InvariantCulture, $"{QuoteName(column.ColumnName)}({length})")
                        + (column.Order == DmColumnOrder.Descending ? " DESC" : string.Empty)
                : QuoteOrderedColumn(column)
        );

        // MySQL and MariaDB have different words for an invisible index. Each reads only the comment that is for it.
        return $"({string.Join(", ", keys)})"
            + string.Concat(own.Options.Select(o => $" {o.Trim()}"))
            + (string.IsNullOrWhiteSpace(own.Parser) ? string.Empty : $" WITH PARSER {own.Parser.Trim()}")
            + (own.IsInvisible ? " /*!80000 INVISIBLE */ /*M!100600 IGNORED */" : string.Empty);
    }

    /// <summary>
    /// Generates an SQL statement to create an empty temporary table with an index, whose expressions MySQL rewrites the way it
    /// rewrote those of the stored indexes.
    /// </summary>
    /// <param name="index">The index, or null for a table without one.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table to copy the columns of.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCreateIndexComparisonTable(DmIndex? index, string? schemaName, string tableName)
    {
        var definition = index is null ? string.Empty : $" (INDEX dm_index {SqlIndexDefinition(index)})";
        return $"CREATE TEMPORARY TABLE {IndexComparisonTable}{definition}"
            + $" SELECT * FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)} LIMIT 0";
    }

    /// <summary>
    /// Generates an SQL statement to read the index of the temporary table.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlGetIndexComparison() => $"SHOW INDEX FROM {IndexComparisonTable}";

    /// <summary>
    /// Generates an SQL statement to drop the temporary table, if it exists.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropIndexComparisonTable() => $"DROP TEMPORARY TABLE IF EXISTS {IndexComparisonTable}";

    #endregion // Index Strings

    #region View Strings

    /// <inheritdoc/>
    /// <remarks>One statement, because neither database can undo dropping the view. It keeps its permissions.</remarks>
    protected override IReadOnlyList<string> SqlUpdateView(string? schemaName, string viewName, string definition)
    {
        SqlExpressionValidator.ValidateViewDefinition(definition, nameof(definition));
        return
        [
            $"CREATE OR REPLACE VIEW {GetSchemaQualifiedIdentifierName(schemaName, viewName)} AS {ReplaceSchemaPlaceholder(schemaName, definition)}",
        ];
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlRenameView(
        string? schemaName,
        string viewName,
        string newViewName,
        string definition
    ) => [SqlRenameFilteredView(schemaName, viewName, newViewName)];

    /// <summary>
    /// Generates the SQL string to get view names.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewNameFilter">The view name filter.</param>
    /// <returns>The SQL string and parameters to get view names.</returns>
    protected override (string sql, object parameters) SqlGetViewNames(
        string? schemaName,
        string? viewNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""
            SELECT
                                TABLE_NAME AS ViewName
                            FROM
                                INFORMATION_SCHEMA.VIEWS
                            WHERE
                                VIEW_DEFINITION IS NOT NULL
                                AND TABLE_SCHEMA = DATABASE()
                                {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND TABLE_NAME LIKE @where ESCAPE '!'"
            )}
                            ORDER BY
                                TABLE_SCHEMA, TABLE_NAME
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Generates the SQL string to get views.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewNameFilter">The view name filter.</param>
    /// <returns>The SQL string and parameters to get views.</returns>
    protected override (string sql, object parameters) SqlGetViews(string? schemaName, string? viewNameFilter)
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""
            SELECT
                                NULL AS SchemaName,
                                TABLE_NAME AS ViewName,
                                VIEW_DEFINITION AS Definition
                            FROM
                                INFORMATION_SCHEMA.VIEWS
                            WHERE
                                VIEW_DEFINITION IS NOT NULL
                                AND TABLE_SCHEMA = DATABASE()
                                {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : "AND TABLE_NAME LIKE @where ESCAPE '!'"
            )}
                            ORDER BY
                                TABLE_SCHEMA, TABLE_NAME
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }
    #endregion // View Strings

    #region Sequence Strings

    /// <summary>
    /// Creates SQL that reads the names of the sequences of a MariaDB database.
    /// </summary>
    /// <param name="sequenceNameFilter">Optional filter for sequence names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetSequenceNames(string? sequenceNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(sequenceNameFilter) ? null : ToLikeString(sequenceNameFilter);
        var sql = $"""
            SELECT TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'SEQUENCE' AND TABLE_SCHEMA = DATABASE()
                {(where is null ? string.Empty : "AND TABLE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY TABLE_NAME
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL that reads a sequence. A cache of 1000 numbers is MariaDB's default.
    /// </summary>
    /// <param name="sequenceName">The name, exactly as the database has it.</param>
    /// <returns>SQL query.</returns>
    protected virtual string SqlGetSequence(string sequenceName) =>
        $"""
            SELECT
                '{sequenceName.Replace("'", "''", StringComparison.Ordinal)}' AS sequence_name,
                start_value,
                increment AS increment_by,
                minimum_value AS min_value,
                maximum_value AS max_value,
                NULLIF(cache_size, 1000) AS cache_size,
                cycle_option AS is_cycling
            FROM {QuoteStoredName(sequenceName)}
            """;

    /// <summary>
    /// Creates SQL that finds the columns whose default uses a sequence.
    /// </summary>
    /// <param name="sequenceName">Sequence name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetColumnsWithSequence(string sequenceName)
    {
        const string sql = """
            SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND LOCATE(CONCAT('(`', DATABASE(), '`.`', @sequenceName, '`)'), COLUMN_DEFAULT) > 0
            """;
        return (sql, new { sequenceName });
    }

    /// <inheritdoc/>
    protected override string SqlRenameSequence(string? schemaName, string sequenceName, string newSequenceName) =>
        $"RENAME TABLE {QuoteStoredName(sequenceName)} TO {QuoteName(newSequenceName)}";

    /// <inheritdoc/>
    protected override string SqlSequenceCycle(bool isCycling) => isCycling ? "CYCLE" : "NOCYCLE";

    /// <inheritdoc/>
    protected override string SqlSequenceCache(int cacheSize) => cacheSize <= 0 ? "NOCACHE" : base.SqlSequenceCache(cacheSize);

    /// <inheritdoc/>
    /// <remarks>The type is only in the limits, because most versions of MariaDB have no type for a sequence.</remarks>
    protected override string? SqlSequenceType(Type type)
    {
        _ = base.SqlSequenceType(type);
        return null;
    }

    #endregion // Sequence Strings

    #region Filtered View Strings

    /// <summary>
    /// Creates SQL that lists the views of the database.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewNameFilter">Optional filter for view names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetFilteredViews(
        string? schemaName,
        string? viewNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? null : ToLikeString(viewNameFilter);
        var sql = $"""
            SELECT TABLE_NAME AS view_name, VIEW_DEFINITION AS view_definition, SECURITY_TYPE AS security_type, CHECK_OPTION AS check_option
            FROM INFORMATION_SCHEMA.VIEWS
            WHERE TABLE_SCHEMA = DATABASE() AND VIEW_DEFINITION IS NOT NULL
                {(where is null ? string.Empty : "AND TABLE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY TABLE_NAME
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Creates SQL that lists the columns of a table or view, without invisible ones.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetViewableColumns(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT COLUMN_NAME
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tableName AND EXTRA NOT LIKE '%INVISIBLE%'
            ORDER BY ORDINAL_POSITION
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), tableName = NormalizeName(tableName) });
    }

    /// <summary>
    /// Creates SQL to create or replace a filtered view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="view">The view.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateFilteredView(
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IEnumerable<string> columns
    )
    {
        ArgumentNullException.ThrowIfNull(view);
        RequireSupportedName("view", view.Name, tableName);

        ValidateFilterCondition(view.Where);

        // The server does not keep the text of the condition, so the view notes it, in a condition that is always true
        var note = $"'dapper_matic:{Encode(NormalizeName(tableName))}:{Encode(view.Where)}' <> ''";
        return $"CREATE OR REPLACE SQL SECURITY DEFINER VIEW {GetSchemaQualifiedIdentifierName(schemaName, view.Name)} AS "
            + $"SELECT {string.Join(", ", columns.Select(QuoteStoredName))} FROM {GetSchemaQualifiedIdentifierName(schemaName, tableName)} "
            + $"WHERE ({view.Where.Replace("{schema}.", string.Empty, StringComparison.Ordinal)}) AND {note}"
            + (view.CheckWrites ? " WITH CASCADED CHECK OPTION" : string.Empty);
    }

    /// <summary>
    /// Creates SQL to rename a view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewName">The view name.</param>
    /// <param name="newViewName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameFilteredView(string? schemaName, string viewName, string newViewName) =>
        $"RENAME TABLE {GetSchemaQualifiedIdentifierName(schemaName, viewName)} TO {GetSchemaQualifiedIdentifierName(schemaName, newViewName)}";

    #endregion // Filtered View Strings

    #region Grant Strings

    /// <summary>
    /// Creates SQL that gets the tables and views on which any role or user has permissions.
    /// </summary>
    /// <returns>SQL query.</returns>
    protected virtual string SqlGetTablesWithPermissions() =>
        "SELECT DISTINCT TABLE_NAME FROM INFORMATION_SCHEMA.TABLE_PRIVILEGES"
        + " WHERE TABLE_SCHEMA = DATABASE() AND PRIVILEGE_TYPE <> 'USAGE'";

    /// <summary>
    /// Creates SQL that lists the permissions on a table or view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table or view name.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetPermissions(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT GRANTEE AS grantee, PRIVILEGE_TYPE AS permission
            FROM INFORMATION_SCHEMA.TABLE_PRIVILEGES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tableName AND PRIVILEGE_TYPE <> 'USAGE'
            ORDER BY GRANTEE, PRIVILEGE_TYPE
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), tableName = NormalizeName(tableName) });
    }

    /// <summary>
    /// Creates SQL to give a role or user permissions on a table or view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table or view name.</param>
    /// <param name="role">The role or user.</param>
    /// <param name="privileges">The permissions.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlGrant(
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges
    ) =>
        $"GRANT {string.Join(", ", GetPrivilegeNames(privileges))} ON {GetSchemaQualifiedIdentifierName(schemaName, tableName)} TO {QuoteAccount(role)}";

    /// <summary>
    /// Creates SQL to take permissions on a table or view away from a role or user.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table or view name.</param>
    /// <param name="role">The role or user.</param>
    /// <param name="privileges">The permissions.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRevoke(
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges
    ) =>
        $"REVOKE {string.Join(", ", GetPrivilegeNames(privileges))} ON {GetSchemaQualifiedIdentifierName(schemaName, tableName)} FROM {QuoteAccount(role)}";

    #endregion // Grant Strings

    #region Role Strings

    /// <summary>
    /// Creates SQL that lists the roles of the server.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="roleNameFilter">Optional filter for role names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetRoles(bool isMariaDb, string? roleNameFilter = null)
    {
        // MySQL does not mark a role: it is a user that cannot connect, because it is locked and has no password
        var isRole = isMariaDb
            ? "is_role = 'Y'"
            : "account_locked = 'Y' AND password_expired = 'Y' AND authentication_string = '' AND Host = '%'";
        var where = string.IsNullOrWhiteSpace(roleNameFilter) ? null : ToLikeString(roleNameFilter);
        var sql = $"""
            SELECT User AS role_name
            FROM mysql.user
            WHERE {isRole}
                {(where is null ? string.Empty : "AND User LIKE @where ESCAPE '!'")}
            ORDER BY User
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL to create a role.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateRole(DmMySqlRole role) => $"CREATE ROLE {QuoteStoredName(role.Name)}";

    /// <summary>
    /// Creates SQL to rename a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="newRoleName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameRole(string roleName, string newRoleName) =>
        $"RENAME USER {QuoteStoredName(roleName)} TO {QuoteStoredName(newRoleName)}";

    /// <summary>
    /// Creates SQL to drop a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropRole(string roleName) => $"DROP ROLE {QuoteStoredName(roleName)}";

    /// <summary>
    /// Creates SQL that lists the members of a role.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetRoleMembers(bool isMariaDb, string roleName)
    {
        // A role that is a member of a MariaDB role has no host
        var sql = isMariaDb
            ? "SELECT IF(Host = '', User, CONCAT(User, '@', Host)) FROM mysql.roles_mapping WHERE Role = @roleName ORDER BY 1"
            : "SELECT CONCAT(TO_USER, '@', TO_HOST) FROM mysql.role_edges WHERE FROM_USER = @roleName AND FROM_HOST = '%' ORDER BY 1";
        return (sql, new { roleName });
    }

    /// <summary>
    /// Creates SQL to add a member to a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlAddRoleMember(string roleName, string memberName) =>
        $"GRANT {QuoteStoredName(roleName)} TO {QuoteAccount(memberName)}";

    /// <summary>
    /// Creates SQL to remove a member from a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRemoveRoleMember(string roleName, string memberName) =>
        $"REVOKE {QuoteStoredName(roleName)} FROM {QuoteAccount(memberName)}";

    /// <summary>
    /// Creates SQL that lists the roles that are active when a user connects, on MySQL with their hosts.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="userName">The user.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetDefaultRoles(bool isMariaDb, string userName)
    {
        var (name, host) = SplitAccount(userName);
        var sql = isMariaDb
            ? "SELECT default_role FROM mysql.user WHERE User = @name AND Host = @host AND default_role <> ''"
            : "SELECT CONCAT(DEFAULT_ROLE_USER, '@', DEFAULT_ROLE_HOST) FROM mysql.default_roles WHERE USER = @name AND HOST = @host";
        return (sql, new { name, host = host ?? "%" });
    }

    /// <summary>
    /// Creates SQL to set the roles that are active when a user connects.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="userName">The user.</param>
    /// <param name="roleNames">The names of the roles, on MySQL with their hosts. MariaDB allows only one.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlSetDefaultRoles(
        bool isMariaDb,
        string userName,
        IReadOnlyCollection<string> roleNames
    ) =>
        $"SET DEFAULT ROLE {(roleNames.Count == 0 ? "NONE" : string.Join(", ", roleNames.Select(r => isMariaDb ? QuoteStoredName(r) : QuoteAccount(r))))} "
        + $"{(isMariaDb ? "FOR" : "TO")} {QuoteAccount(userName)}";

    #endregion // Role Strings

    #region User Strings

    /// <summary>
    /// Creates SQL that lists the users of the server, without roles and those that the server has itself.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="userNameFilter">Optional filter for user names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetUsers(bool isMariaDb, string? userNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(userNameFilter) ? null : ToLikeString(userNameFilter);
        var filter = where is null ? string.Empty : "AND User LIKE @where ESCAPE '!'";
        var sql = isMariaDb
            ? $"""
                SELECT CONCAT(User, '@', Host) AS user_name, IF(JSON_VALUE(Priv, '$.account_locked') IN ('1', 'true'), 1, 0) AS is_locked
                FROM mysql.global_priv
                WHERE User NOT IN ('', 'mariadb.sys', 'PUBLIC') AND COALESCE(JSON_VALUE(Priv, '$.is_role'), '0') NOT IN ('1', 'true')
                    {filter}
                ORDER BY User, Host
                """
            : $"""
                SELECT CONCAT(User, '@', Host) AS user_name, IF(account_locked = 'Y', 1, 0) AS is_locked
                FROM mysql.user
                WHERE User <> '' AND User NOT LIKE 'mysql.%'
                    AND NOT (account_locked = 'Y' AND password_expired = 'Y' AND authentication_string = '' AND Host = '%')
                    {filter}
                ORDER BY User, Host
                """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL to create a user.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="user">The user, with a password.</param>
    /// <returns>SQL statement and parameters.</returns>
    protected virtual (string sql, object parameters) SqlCreateUser(bool isMariaDb, DmMySqlUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return SqlSetUser("CREATE USER", isMariaDb, user);
    }

    /// <summary>
    /// Creates SQL to change a user.
    /// </summary>
    /// <param name="isMariaDb">Whether the server is MariaDB.</param>
    /// <param name="user">The user as it should be.</param>
    /// <returns>SQL statement and parameters.</returns>
    protected virtual (string sql, object parameters) SqlAlterUser(bool isMariaDb, DmMySqlUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return SqlSetUser("ALTER USER", isMariaDb, user);
    }

    /// <summary>
    /// Creates SQL to rename a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="newUserName">The new name.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlRenameUser(string userName, string newUserName) =>
        $"RENAME USER {QuoteAccount(userName)} TO {QuoteAccount(newUserName)}";

    /// <summary>
    /// Creates SQL to drop a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropUser(string userName) => $"DROP USER {QuoteAccount(userName)}";

    #endregion // User Strings

    #region Function Strings

    /// <summary>
    /// Creates SQL that lists the functions that only return a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionNameFilter">Optional filter for function names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetSessionValueFunctions(
        string? schemaName,
        string? functionNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(functionNameFilter) ? null : ToLikeString(functionNameFilter);
        var sql = $"""
            SELECT
                r.ROUTINE_NAME AS function_name,
                SUBSTRING_INDEX(r.ROUTINE_DEFINITION, '@', -1) AS session_value_name,
                IF(r.DATA_TYPE IN ('smallint', 'int', 'bigint'), r.DATA_TYPE, r.DTD_IDENTIFIER) AS sql_type
            FROM INFORMATION_SCHEMA.ROUTINES r
            WHERE r.ROUTINE_SCHEMA = DATABASE() AND r.ROUTINE_TYPE = 'FUNCTION'
                AND r.ROUTINE_DEFINITION REGEXP '^RETURN[[:space:]]+@[A-Za-z0-9_.$]+$'
                AND NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.PARAMETERS p
                    WHERE p.SPECIFIC_SCHEMA = r.ROUTINE_SCHEMA AND p.SPECIFIC_NAME = r.SPECIFIC_NAME
                        AND p.ROUTINE_TYPE = 'FUNCTION' AND p.ORDINAL_POSITION > 0)
                {(where is null ? string.Empty : "AND r.ROUTINE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY r.ROUTINE_NAME
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Creates SQL that counts the functions with a name.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlDoesFunctionExist(string? schemaName, string functionName)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.ROUTINES
            WHERE ROUTINE_SCHEMA = DATABASE() AND ROUTINE_TYPE = 'FUNCTION' AND ROUTINE_NAME = @functionName
            """;
        return (sql, new { schemaName = NormalizeSchemaName(schemaName), functionName = NormalizeName(functionName) });
    }

    /// <summary>
    /// Creates SQL to create a function that returns a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="sessionValueName">The name of the session value.</param>
    /// <param name="sqlType">The MySQL type of the value.</param>
    /// <param name="usesTableCollation">Whether text has the collation of the tables that DapperMatic creates.</param>
    /// <returns>SQL statement.</returns>
    /// <exception cref="ArgumentException">The name is not one that MySQL accepts for a variable.</exception>
    protected virtual string SqlCreateSessionValueFunction(
        string? schemaName,
        string functionName,
        string sessionValueName,
        string sqlType,
        bool usesTableCollation
    )
    {
        RequireSupportedName("function", functionName);

        if (!SessionValueName().IsMatch(sessionValueName))
        {
            throw new ArgumentException(
                $"'{sessionValueName}' is not a MySQL variable name.",
                nameof(sessionValueName)
            );
        }

        // With DETERMINISTIC the server calls the function once for a query, and can use an index
        var collation =
            usesTableCollation && sqlType.Contains("char", StringComparison.OrdinalIgnoreCase)
                ? $" CHARACTER SET utf8mb4 COLLATE {DefaultCollation}"
                : string.Empty;
        return $"CREATE FUNCTION {GetSchemaQualifiedIdentifierName(schemaName, functionName)}() RETURNS {sqlType}{collation}"
            + $" DETERMINISTIC NO SQL RETURN @{sessionValueName}";
    }

    /// <summary>
    /// Creates SQL to drop a function.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropFunction(string? schemaName, string functionName) =>
        $"DROP FUNCTION {GetSchemaQualifiedIdentifierName(schemaName, functionName)}";

    /// <summary>
    /// Creates SQL that reads which accounts have permissions on a function. Dropping the function takes them away.
    /// </summary>
    /// <param name="functionName">The name of the function, exactly as it is stored.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetFunctionPermissions(string functionName)
    {
        const string sql = """
            SELECT User, Host, CONCAT(Proc_priv) AS Privileges, CURRENT_USER() AS CurrentAccount,
                @@automatic_sp_privileges = 0 AS StaysAfterDrop
            FROM mysql.procs_priv
            WHERE Db = DATABASE() AND Routine_name = @functionName AND Routine_type = 'FUNCTION'
            """;
        return (sql, new { functionName });
    }

    /// <summary>
    /// Creates SQL that gives an account its permissions on a function.
    /// </summary>
    /// <param name="functionName">The name of the function, exactly as it is stored.</param>
    /// <param name="user">The name of the account.</param>
    /// <param name="host">The host of the account, which is empty for a role of MariaDB.</param>
    /// <param name="privileges">The permissions, as <c>mysql.procs_priv</c> has them.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlGrantFunction(string functionName, string user, string host, string privileges)
    {
        ArgumentNullException.ThrowIfNull(privileges);
        var all = privileges.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var given = all.Where(p => !p.Equals("Grant", StringComparison.OrdinalIgnoreCase)).ToList();
        return $"GRANT {(given.Count == 0 ? "USAGE" : string.Join(", ", given).ToUpperInvariant())}"
            + $" ON FUNCTION {QuoteStoredName(functionName)}"
            + $" TO {QuoteStoredName(user)}{(string.IsNullOrEmpty(host) ? string.Empty : $"@{QuoteStoredName(host)}")}"
            + (given.Count == all.Length ? string.Empty : " WITH GRANT OPTION");
    }

    /// <summary>
    /// Creates SQL that gets the names of the functions of the database.
    /// </summary>
    /// <param name="functionNameFilter">Optional filter for function names.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetFunctionNames(string? functionNameFilter = null)
    {
        var where = string.IsNullOrWhiteSpace(functionNameFilter) ? null : ToLikeString(functionNameFilter);
        var sql = $"""
            SELECT ROUTINE_NAME
            FROM INFORMATION_SCHEMA.ROUTINES
            WHERE ROUTINE_SCHEMA = DATABASE() AND ROUTINE_TYPE = 'FUNCTION'
                {(where is null ? string.Empty : "AND ROUTINE_NAME LIKE @where ESCAPE '!'")}
            ORDER BY ROUTINE_NAME
            """;
        return (sql, new { where });
    }

    /// <summary>
    /// Creates SQL that gets the statement that created a function.
    /// </summary>
    /// <param name="functionName">The name of the function, exactly as it is stored.</param>
    /// <returns>SQL statement.</returns>
    /// <remarks>MySQL loses the escapes of quotes in <c>INFORMATION_SCHEMA.ROUTINES</c>.</remarks>
    protected virtual string SqlShowCreateFunction(string functionName) => $"SHOW CREATE FUNCTION {QuoteStoredName(functionName)}";

    /// <inheritdoc/>
    protected override string SqlCreateFunction(DmProviderFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var own = (DmMySqlFunction)function;
        var access = own.DataAccess switch
        {
            DmMySqlFunctionDataAccess.NoSql => " NO SQL",
            DmMySqlFunctionDataAccess.ReadsSqlData => " READS SQL DATA",
            DmMySqlFunctionDataAccess.ModifiesSqlData => " MODIFIES SQL DATA",
            _ => string.Empty,
        };
        var schemaName = own.SchemaName;
        var body = ReplaceSchemaPlaceholder(schemaName, own.Body!);
        return $"CREATE{SqlDefiner(own.StoredDefiner)} FUNCTION {GetSchemaQualifiedIdentifierName(schemaName, own.FunctionName)}"
            + $"({EndComment(ReplaceSchemaPlaceholder(schemaName, own.Parameters ?? string.Empty))})"
            + $" RETURNS {EndComment(ReplaceSchemaPlaceholder(schemaName, own.Returns))}"
            + (own.IsDeterministic ? " DETERMINISTIC" : string.Empty)
            + access
            + (own.IsSecurityInvoker ? " SQL SECURITY INVOKER" : string.Empty)
            + (own.Comment is null ? string.Empty : $" COMMENT '{own.Comment.Replace("\\", @"\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'")
            + (FunctionBlockRegex().IsMatch(body) ? $"\n{body}" : $"\nBEGIN\n{body}\nEND");
    }

    /// <inheritdoc/>
    /// <remarks>MySQL has no statement for it, so the function is created again under its new name.</remarks>
    protected override IReadOnlyList<string> SqlRenameFunction(DmProviderFunction stored, string newFunctionName)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored.OtherFeatures is { } features
            ? throw new ChangeRefusedException(
                $"Function '{stored.FunctionName}' cannot be renamed, because that would lose {features}."
            )
            : [SqlCreateFunction(stored.WithName(stored.SchemaName, newFunctionName)), SqlDropFunction(stored)];
    }

    #endregion // Function Strings

    #region Trigger Strings

    /// <summary>
    /// Creates SQL that reads the account whose permissions the session has.
    /// </summary>
    /// <returns>SQL query.</returns>
    protected virtual string SqlGetCurrentUser() => "SELECT CURRENT_USER()";

    /// <summary>
    /// Creates a trigger that does nothing, to find out whether the user can create one for an account.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tableName">The table.</param>
    /// <param name="definer">The account, in quotes.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateEmptyTrigger(string triggerName, string tableName, string definer) =>
        $"CREATE{SqlDefiner(definer)} TRIGGER {QuoteName(triggerName)} AFTER DELETE ON {QuoteName(tableName)} FOR EACH ROW BEGIN END";

    /// <summary>
    /// Creates SQL that drops a trigger of <see cref="SqlCreateEmptyTrigger"/>.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlDropEmptyTrigger(string triggerName) => $"DROP TRIGGER {QuoteName(triggerName)}";

    /// <summary>
    /// Creates SQL that sets the SQL mode of the session.
    /// </summary>
    /// <param name="sqlMode">The mode, as the server gave it.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlSetSqlMode(string sqlMode) =>
        $"SET SESSION sql_mode = '{sqlMode?.Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>
    /// Creates the clause that keeps the account that a trigger or a function belongs to.
    /// </summary>
    /// <param name="definer">The account, in quotes, or null for the current one.</param>
    /// <returns>The clause with a space before it, or nothing.</returns>
    protected static string SqlDefiner(string? definer) => definer is null ? string.Empty : $" DEFINER={definer}";

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetTablesWithTriggers(string? schemaName) =>
        ("SELECT DISTINCT EVENT_OBJECT_TABLE FROM INFORMATION_SCHEMA.TRIGGERS WHERE TRIGGER_SCHEMA = DATABASE()", new { });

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
            SELECT TRIGGER_NAME, ACTION_TIMING, EVENT_MANIPULATION
            FROM INFORMATION_SCHEMA.TRIGGERS
            WHERE TRIGGER_SCHEMA = DATABASE() AND EVENT_OBJECT_TABLE = @tableName
                {(where is null ? string.Empty : "AND TRIGGER_NAME LIKE @where ESCAPE '!'")}
            ORDER BY ACTION_TIMING DESC, EVENT_MANIPULATION, ACTION_ORDER
            """;
        return (sql, new { tableName = NormalizeName(tableName), where });
    }

    /// <summary>
    /// Creates SQL that gets the statement that created a trigger.
    /// </summary>
    /// <param name="triggerName">The name of the trigger, exactly as it is stored.</param>
    /// <returns>SQL statement.</returns>
    /// <remarks>MySQL loses the escapes of quotes in <c>INFORMATION_SCHEMA.TRIGGERS</c>.</remarks>
    protected virtual string SqlShowCreateTrigger(string triggerName) => $"SHOW CREATE TRIGGER {QuoteStoredName(triggerName)}";

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlCreateTrigger(string? schemaName, string tableName, DmProviderTrigger trigger) =>
        [SqlCreateTrigger(schemaName, tableName, (DmMySqlTrigger)trigger, nextTriggerName: null)];

    /// <summary>
    /// Creates SQL that creates a trigger.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="nextTriggerName">The trigger to run before, or null to run after all others.</param>
    /// <returns>SQL statement.</returns>
    protected virtual string SqlCreateTrigger(
        string? schemaName,
        string tableName,
        DmMySqlTrigger trigger,
        string? nextTriggerName
    )
    {
        ArgumentNullException.ThrowIfNull(trigger);
        var columns = trigger.UpdateOf.Count == 0 ? string.Empty : $" OF {string.Join(", ", trigger.UpdateOf.Select(QuoteName))}";
        var events = trigger
            .Events.ToString()
            .Split(", ")
            .Select(e => e == nameof(DmMySqlTriggerEvents.Update) ? $"UPDATE{columns}" : e.ToUpperInvariant());
        var body = ReplaceSchemaPlaceholder(schemaName, trigger.Body!);
        return $"CREATE{SqlDefiner(trigger.StoredDefiner)} TRIGGER {QuoteName(trigger.Name)} {trigger.Timing.ToString().ToUpperInvariant()} {string.Join(" OR ", events)}"
            + $" ON {GetSchemaQualifiedIdentifierName(schemaName, tableName)} FOR EACH ROW "
            + (nextTriggerName is null ? string.Empty : $"PRECEDES {QuoteStoredName(nextTriggerName)} ")
            + (IsTriggerBlock(body) ? body : $"BEGIN\n{body}\nEND");
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlDropTrigger(string? schemaName, string tableName, DmProviderTrigger stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return [$"DROP TRIGGER {QuoteStoredName(stored.Name)}"];
    }

    /// <inheritdoc/>
    /// <remarks>The trigger keeps its place among those for the same event.</remarks>
    protected override IReadOnlyList<string> SqlChangeTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        DmProviderTrigger trigger
    )
    {
        var (existing, declared) = ((DmMySqlTrigger)stored, (DmMySqlTrigger)trigger);
        var keepsPlace = existing.Timing == declared.Timing && existing.Events == declared.Events;
        return
        [
            .. SqlDropTrigger(schemaName, tableName, stored),
            SqlCreateTrigger(schemaName, tableName, declared.OwnedBy(existing), keepsPlace ? existing.NextTriggerName : null),
        ];
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The trigger is created again with the text that it has, which can mean something else in another SQL mode.
    /// </remarks>
    protected override IReadOnlyList<string> SqlRenameTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        string newTriggerName
    )
    {
        var rename = base.SqlRenameTrigger(schemaName, tableName, stored, newTriggerName);
        return stored is DmMySqlTrigger { StoredSqlMode: { } mode, SessionSqlMode: { } sessionMode } && mode != sessionMode
            ? [SqlSetSqlMode(mode), .. rename, SqlSetSqlMode(sessionMode)]
            : rename;
    }

    #endregion // Trigger Strings

    private (string sql, object parameters) SqlSetUser(string command, bool isMariaDb, DmMySqlUser user)
    {
        // The drivers write a parameter into the text themselves, and escape it for the mode the server is in. MariaDB writes
        // the statement to its log with the password, so it gets the hash.
        var password = user.Password switch
        {
            null => string.Empty,
            _ when isMariaDb => $" IDENTIFIED BY PASSWORD '{HashPassword(user.Password)}'",
            _ => " IDENTIFIED BY @password",
        };
        return (
            $"{command} {QuoteAccount(user.Name)}{password} ACCOUNT {(user.IsLocked ? "LOCK" : "UNLOCK")}",
            new { password = isMariaDb ? null : user.Password }
        );
    }

    /// <summary>
    /// Creates the hash that MariaDB stores for a password, as its function PASSWORD does.
    /// </summary>
    [SuppressMessage(
        "Security",
        "CA5350:Do Not Use Weak Cryptographic Algorithms",
        Justification = "MariaDB defines the hash."
    )]
    private static string HashPassword(string password) =>
        $"*{Convert.ToHexString(SHA1.HashData(SHA1.HashData(Encoding.UTF8.GetBytes(password))))}";

    // Without a host, the name can be that of a role
    private string QuoteAccount(string account)
    {
        var (name, host) = SplitAccount(account);
        return host is null ? QuoteStoredName(name) : $"{QuoteStoredName(name)}@{QuoteStoredName(host)}";
    }

    private static (string Name, string? Host) SplitAccount(string account)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        account = DmMySqlUser.WithoutAnyHost(account.Trim());
        var at = account.LastIndexOf('@');
        return at < 1 ? (account, null) : (account[..at], account[(at + 1)..]);
    }

    /// <summary>
    /// Refuses a condition that could contain more than a condition.
    /// </summary>
    private static void ValidateFilterCondition(string condition)
    {
        var quoted = QuotedText().Matches(condition);
        if (quoted.Any(m => m.Value.Contains('\\', StringComparison.Ordinal)))
        {
            // Whether a backslash escapes the next character depends on the mode of the server
            throw new ArgumentException(
                "Quoted text in a condition cannot have a backslash",
                nameof(condition)
            );
        }

        if (quoted.Any(m => m.Value[0] == '`' && m.Value.IndexOfAny(['\'', '"']) >= 0))
        {
            throw new ArgumentException(
                "A name in a condition cannot have a quote",
                nameof(condition)
            );
        }

        if (QuotedText().Replace(condition, string.Empty).Contains('#', StringComparison.Ordinal))
        {
            throw new ArgumentException("A condition cannot have a comment", nameof(condition));
        }

        // A parenthesis in a name does not count
        SqlExpressionValidator.ValidateCondition(
            QuotedText().Replace(condition, m => m.Value[0] == '`' ? "x" : m.Value),
            nameof(condition)
        );
    }

    [GeneratedRegex("""'(?:[^']|'')*'|"(?:[^"]|"")*"|`(?:[^`]|``)*`""")]
    private static partial Regex QuotedText();
}
