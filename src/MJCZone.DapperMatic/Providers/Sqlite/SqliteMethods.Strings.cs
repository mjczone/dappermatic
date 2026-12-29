using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Security;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    #region Schema Strings
    #endregion // Schema Strings

    #region Table Strings

    /// <inheritdoc/>
    protected override string SqlColumnType(DmColumn column, Version dbVersion)
    {
        // IF the column is an autoincrement column, the type MUST be INTEGER
        // https://www.sqlite.org/autoinc.html
        if (column.IsAutoIncrement)
        {
            return SqliteTypes.sql_integer;
        }

        return base.SqlColumnType(column, dbVersion);
    }

    /// <inheritdoc/>
    protected override string SqlInlinePrimaryKeyAutoIncrementColumnConstraint(DmColumn column, string columnType)
    {
        return "AUTOINCREMENT";
    }

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlDoesTableExist(string? schemaName, string tableName)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE
                type = 'table'
                AND name = @tableName
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), tableName = NormalizeName(tableName) });
    }

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetTableNames(
        string? schemaName,
        string? tableNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(tableNameFilter) ? string.Empty : ToLikeString(tableNameFilter);

        var sql = $"""

                            SELECT name
                            FROM sqlite_master
                            WHERE
                                type = 'table'
                                AND name NOT LIKE 'sqlite\_%' ESCAPE '\'
                                {(
                string.IsNullOrWhiteSpace(where) ? null : " AND name LIKE @where"
            )}
                            ORDER BY name
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Generates an SQL statement to copy a table and its rows to a new temporary table.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="temporaryTableName">The name of the temporary table.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCopyToTemporaryTable(string tableName, string temporaryTableName)
    {
        return $"CREATE TEMP TABLE {GetQuotedIdentifier(temporaryTableName)} AS SELECT * FROM {GetQuotedIdentifier(tableName)}";
    }

    /// <summary>
    /// Generates an SQL statement to copy rows from one table to another.
    /// </summary>
    /// <param name="fromTableName">The table to copy the rows from.</param>
    /// <param name="toTableName">The table to copy the rows to.</param>
    /// <param name="columnNames">The columns to copy, which both tables have.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCopyRows(string fromTableName, string toTableName, IEnumerable<string> columnNames)
    {
        var columns = string.Join(", ", columnNames.Select(GetQuotedIdentifier));
        return $"INSERT INTO {QuoteName(toTableName)} ({columns}) SELECT {columns} FROM {GetQuotedIdentifier(fromTableName)}";
    }

    /// <summary>
    /// Generates an SQL statement to drop a table by its exact name.
    /// </summary>
    /// <param name="tableName">The name of the table, exactly as the database has it.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropStoredTable(string tableName)
    {
        return $"DROP TABLE {GetQuotedIdentifier(tableName)}";
    }

    #endregion // Table Strings

    #region Column Strings
    #endregion // Column Strings

    #region Check Constraint Strings
    #endregion // Check Constraint Strings

    #region Default Constraint Strings

    /// <summary>
    /// Generates the SQL string for inline default column constraint.
    /// SQLite doesn't support named default constraints, so this returns only the DEFAULT clause.
    /// </summary>
    /// <param name="constraintName">The constraint name (ignored in SQLite).</param>
    /// <param name="defaultExpression">The default expression.</param>
    /// <returns>The SQL string for inline default column constraint.</returns>
    protected override string SqlInlineDefaultColumnConstraint(string constraintName, string defaultExpression)
    {
        SqlExpressionValidator.ValidateDefaultExpression(defaultExpression, nameof(defaultExpression));

        defaultExpression = defaultExpression.Trim();

        // SQLite requires parentheses around function calls in DEFAULT clauses
        var addParentheses =
            (defaultExpression.Contains(' ', StringComparison.OrdinalIgnoreCase) || IsFunctionCall(defaultExpression))
            && !(defaultExpression.StartsWith('(') && defaultExpression.EndsWith(')'))
            && !(defaultExpression.StartsWith('"') && defaultExpression.EndsWith('"'))
            && !(defaultExpression.StartsWith('\'') && defaultExpression.EndsWith('\''));

        return $"DEFAULT {(addParentheses ? $"({defaultExpression})" : defaultExpression)}";
    }
    #endregion // Default Constraint Strings

    #region Primary Key Strings
    #endregion // Primary Key Strings

    #region Unique Constraint Strings
    #endregion // Unique Constraint Strings

    #region Foreign Key Constraint Strings
    #endregion // Foreign Key Constraint Strings

    #region Index Strings

    /// <inheritdoc/>
    protected override string SqlDropIndex(string? schemaName, string tableName, string indexName)
    {
        return $"DROP INDEX {GetSchemaQualifiedIdentifierName(schemaName, indexName)}";
    }
    #endregion // Index Strings

    #region View Strings

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetViewNames(
        string? schemaName,
        string? viewNameFilter = null
    )
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""

                            SELECT
                                m.name AS ViewName
                            FROM sqlite_master AS m
                            WHERE
                                m.TYPE = 'view'
                                AND m.name NOT LIKE 'sqlite\_%' ESCAPE '\'
                                {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND m.name LIKE @where"
            )}
                            ORDER BY
                                m.name
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetViews(string? schemaName, string? viewNameFilter)
    {
        var where = string.IsNullOrWhiteSpace(viewNameFilter) ? string.Empty : ToLikeString(viewNameFilter);

        var sql = $"""

                            SELECT
                                NULL as SchemaName,
                                m.name AS ViewName,
                                m.SQL AS Definition
                            FROM sqlite_master AS m
                            WHERE
                                m.TYPE = 'view'
                                AND m.name NOT LIKE 'sqlite\_%' ESCAPE '\'
                                {(
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND m.name LIKE @where"
            )}
                            ORDER BY
                                m.name
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

#pragma warning disable SA1201 // Elements should appear in the correct order
    private static readonly char[] WhiteSpaceCharacters = [' ', '\t', '\n', '\r'];
#pragma warning restore SA1201 // Elements should appear in the correct order

    /// <inheritdoc/>
    protected override string NormalizeViewDefinition(string definition)
    {
        definition = definition.Trim();

        // split the view by the first AS keyword surrounded by whitespace
        string? viewDefinition = null;
        for (var i = 0; i < definition.Length; i++)
        {
            if (
                i <= 0
                || definition[i] != 'A'
                || definition[i + 1] != 'S'
                || !WhiteSpaceCharacters.Contains(definition[i - 1])
                || !WhiteSpaceCharacters.Contains(definition[i + 2])
            )
            {
                continue;
            }

            viewDefinition = definition[(i + 3)..].Trim();
            break;
        }

        if (string.IsNullOrWhiteSpace(viewDefinition))
        {
            throw new InvalidDataException("Could not parse view definition: " + definition);
        }

        return viewDefinition;
    }
    #endregion // View Strings
}
