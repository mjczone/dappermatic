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
    /// <remarks>An application can register collations with any name.</remarks>
    protected override string SqlCollate(string collation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(collation);
        return $"COLLATE {QuoteStoredName(collation)}";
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
                string.IsNullOrWhiteSpace(where) ? null : " AND name LIKE @where ESCAPE '!'"
            )}
                            ORDER BY name
            """;

        return (sql, new { schemaName = NormalizeSchemaName(schemaName), where });
    }

    /// <summary>
    /// Generates an SQL statement to get the statements that created a table, its indexes and its triggers, in this order.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetTableStatements(string tableName)
    {
        const string sql = """
            SELECT type, name, sql
            FROM sqlite_master
            WHERE
                tbl_name = @tableName COLLATE NOCASE
                AND type IN ('table', 'index', 'trigger')
                AND sql IS NOT NULL
            ORDER BY
                CASE type WHEN 'table' THEN 1 WHEN 'index' THEN 2 ELSE 3 END,
                rowid
            """;

        return (sql, new { tableName });
    }

    /// <summary>
    /// Generates an SQL statement to copy a table and its rows to a new temporary table.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="temporaryTableName">The name of the temporary table.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCopyToTemporaryTable(string tableName, string temporaryTableName)
    {
        return $"CREATE TEMP TABLE {QuoteStoredName(temporaryTableName)} AS SELECT * FROM {QuoteStoredName(tableName)}";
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
        var columns = string.Join(", ", columnNames.Select(QuoteStoredName));
        return $"INSERT INTO {QuoteStoredName(toTableName)} ({columns}) SELECT {columns} FROM {QuoteStoredName(fromTableName)}";
    }

    /// <summary>
    /// Generates an SQL statement to get the last number that an AUTOINCREMENT column gave.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetLastAutoIncrement(string tableName)
    {
        return ("SELECT seq FROM sqlite_sequence WHERE name = @tableName COLLATE NOCASE", new { tableName });
    }

    /// <summary>
    /// Generates an SQL statement to set the last number that an AUTOINCREMENT column gave.
    /// </summary>
    /// <param name="tableName">The table name, exactly as the database has it.</param>
    /// <param name="last">The number.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlSetLastAutoIncrement(string tableName, long last)
    {
        const string sql = """
            DELETE FROM sqlite_sequence WHERE name = @tableName;
            INSERT INTO sqlite_sequence (name, seq) VALUES (@tableName, @last);
            """;

        return (sql, new { tableName, last });
    }

    /// <summary>
    /// Generates an SQL statement to drop a table by its exact name.
    /// </summary>
    /// <param name="tableName">The name of the table, exactly as the database has it.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlDropStoredTable(string tableName)
    {
        return $"DROP TABLE {QuoteStoredName(tableName)}";
    }

    /// <summary>
    /// Generates the SQL statements that compile every trigger of a table, and change nothing.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNames">The columns that can be written.</param>
    /// <returns>The SQL statements.</returns>
    /// <remarks>EXPLAIN compiles a statement together with the triggers it fires.</remarks>
    protected virtual string[] SqlCompileTriggers(string tableName, IEnumerable<string> columnNames)
    {
        var name = QuoteStoredName(tableName);
        var assignments = string.Join(", ", columnNames.Select(c => $"{QuoteStoredName(c)} = {QuoteStoredName(c)}"));
        return
        [
            $"EXPLAIN INSERT INTO {name} DEFAULT VALUES",
            $"EXPLAIN UPDATE {name} SET {assignments}",
            $"EXPLAIN DELETE FROM {name}",
        ];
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

        // SQLite requires parentheses around everything in a DEFAULT clause but a single value or a number with a sign
        var tokens = SqliteToken.Split(defaultExpression);
        var addParentheses =
            tokens.Count > 2 || (tokens.Count == 2 && !(tokens[0].Text is "-" or "+" && !tokens[1].IsGroup));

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

    /// <summary>
    /// Generates an SQL statement to create an index again under another name. Everything else in its statement stays, also what a
    /// <see cref="DmIndex"/> cannot express.
    /// </summary>
    /// <param name="createIndexSql">The statement that created the index, as SQLite stores it.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlCreateRenamedIndex(string createIndexSql, string newIndexName)
    {
        var tokens = SqliteToken.Split(createIndexSql);
        var name = tokens[tokens.FindIndex(t => t.Is("INDEX")) + 1];
        return $"{createIndexSql[..name.Start]}{QuoteName(newIndexName)}{createIndexSql[name.End..]}";
    }

    /// <summary>
    /// Generates an SQL statement to get the statement that created an index.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <returns>The SQL statement and its parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetIndexStatement(string indexName)
    {
        return (
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = @indexName COLLATE NOCASE",
            new { indexName }
        );
    }

    /// <inheritdoc/>
    protected override string SqlDropIndex(string? schemaName, string tableName, string indexName)
    {
        return $"DROP INDEX {GetSchemaQualifiedIdentifierName(schemaName, indexName)}";
    }

    /// <inheritdoc/>
    protected override string SqlIndexDefinition(DmIndex index)
    {
        if (index is not DmSqliteIndex own)
        {
            return base.SqlIndexDefinition(index);
        }

        ValidateIndexExpressions(own);

        var keys = own.Columns.Select(
            (column, i) =>
                own.Collations.ElementAtOrDefault(i) is { } collation && !string.IsNullOrWhiteSpace(collation)
                    ? $"{QuoteName(column.ColumnName)} COLLATE {QuoteStoredName(collation.Trim())}"
                        + (column.Order == DmColumnOrder.Descending ? " DESC" : string.Empty)
                    : QuoteOrderedColumn(column)
        );
        return $"({string.Join(", ", keys)})" + (own.Condition is null ? string.Empty : $" WHERE {own.Condition}");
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
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND m.name LIKE @where ESCAPE '!'"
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
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND m.name LIKE @where ESCAPE '!'"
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

    #region Trigger Strings

    /// <inheritdoc/>
    protected override (string sql, object parameters) SqlGetTablesWithTriggers(string? schemaName) =>
        ("SELECT DISTINCT tbl_name FROM sqlite_master WHERE type = 'trigger'", new { });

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
            SELECT name, sql
            FROM sqlite_master
            WHERE type = 'trigger' AND tbl_name = @tableName COLLATE NOCASE
                {(where is null ? string.Empty : "AND name LIKE @where ESCAPE '!'")}
            ORDER BY name
            """;
        return (sql, new { tableName = NormalizeName(tableName), where });
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlCreateTrigger(string? schemaName, string tableName, DmProviderTrigger trigger)
    {
        var own = (DmSqliteTrigger)trigger;
        if (own.When is not null)
        {
            SqlExpressionValidator.ValidateCondition(own.When, nameof(trigger));
        }

        var columns = own.UpdateOf.Count == 0 ? string.Empty : $" OF {string.Join(", ", own.UpdateOf.Select(QuoteName))}";
        return
        [
            $"CREATE TRIGGER {QuoteName(own.Name)} {own.Timing.ToString().ToUpperInvariant()} {own.Event.ToString().ToUpperInvariant()}{columns}"
                + $" ON {GetSchemaQualifiedIdentifierName(schemaName, tableName)} FOR EACH ROW"
                + (own.When is null ? string.Empty : $" WHEN ({ReplaceSchemaPlaceholder(schemaName, own.When)})")
                + $" BEGIN\n{ReplaceSchemaPlaceholder(schemaName, own.Body!)}\nEND",
        ];
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SqlDropTrigger(string? schemaName, string tableName, DmProviderTrigger stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return [$"DROP TRIGGER {QuoteStoredName(stored.Name)}"];
    }

    #endregion // Trigger Strings
}
