using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    #region Schema Strings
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
        return $"EXEC sp_rename '{GetSchemaQualifiedIdentifierName(schemaName, tableName)}', '{NormalizeName(newTableName)}'";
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
        var collate = collation is null ? string.Empty : $" COLLATE {collation}";
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} ALTER COLUMN {GetQuotedIdentifier(columnName)} {sqlType}{collate} {(isNullable ? "NULL" : "NOT NULL")}";
    }

    #endregion // Column Strings

    #region Check Constraint Strings

    /// <summary>
    /// Generates an SQL statement to add back a check constraint that was read from the database.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint, exactly as the database has it.</param>
    /// <param name="definition">The condition in parentheses, as the database wrote it.</param>
    /// <returns>The SQL statement.</returns>
    protected virtual string SqlRestoreCheckConstraint(
        string? schemaName,
        string tableName,
        string constraintName,
        string definition
    )
    {
        return $"ALTER TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)} WITH CHECK ADD CONSTRAINT {GetQuotedIdentifier(constraintName)} CHECK {definition}";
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
    #endregion // Index Strings

    #region View Strings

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
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND v.[name] LIKE @where"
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
                string.IsNullOrWhiteSpace(where) ? string.Empty : " AND v.[name] LIKE @where"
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
}
