using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <summary>
    /// Renames a column if it exists in the specified table using SQL Server's sp_rename stored procedure.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The current column name.</param>
    /// <param name="newColumnName">The new column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was renamed, otherwise false.</returns>
    public override async Task<bool> RenameColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string newColumnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newColumnName);
        RequireSupportedName("column", newColumnName, tableName);

        // Check if the column exists
        if (
            !await DoesColumnExistAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        // Check if a column with the new name already exists
        if (
            await DoesColumnExistAsync(db, schemaName, tableName, newColumnName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        // Normalize names
        (schemaName, tableName, columnName) = NormalizeNames(schemaName, tableName, columnName);
        newColumnName = NormalizeName(newColumnName);

        // Build the full object name for sp_rename
        var schemaQualifiedTableName = GetSchemaQualifiedIdentifierName(schemaName, tableName);
        var fullColumnName = $"{schemaQualifiedTableName}.{GetQuotedIdentifier(columnName)}";

        // SQL Server refuses to rename a column that a CHECK constraint uses ("participates in enforced
        // dependencies"). Those checks are dropped, the column renamed, and the checks added back over the new
        // name, in one transaction. SQL Server stores check definitions with bracketed column names, so the
        // column is found -- and replaced -- as [name].
        var (checksSql, checksParameters) = SqlGetCheckConstraintsOfColumn(schemaName, tableName, columnName);
        var checks = await QueryAsync<(
            string name,
            string definition,
            bool is_disabled,
            bool is_not_trusted,
            bool is_not_for_replication
        )>(db, checksSql, checksParameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (checks.Count > 0 && db.State != ConnectionState.Open)
        {
            db.Open();
        }

        var ownTx = checks.Count > 0 && tx is null ? db.BeginTransaction() : null;
        var activeTx = tx ?? ownTx;

        try
        {
            foreach (var check in checks)
            {
                await ExecuteAsync(
                        db,
                        SqlDropStoredCheckConstraint(schemaName, tableName, check.name),
                        tx: activeTx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            // sp_rename 'schema.table.oldcolumn', 'newcolumn', 'COLUMN'
            await SpRenameAsync(db, fullColumnName, newColumnName, "COLUMN", activeTx, cancellationToken)
                .ConfigureAwait(false);

            foreach (var check in checks)
            {
                var definition = check.definition.Replace(
                    QuoteStoredName(columnName),
                    QuoteStoredName(newColumnName),
                    StringComparison.OrdinalIgnoreCase
                );

                await ExecuteAsync(
                        db,
                        SqlRestoreCheckConstraint(
                            schemaName,
                            tableName,
                            check.name,
                            definition,
                            check.is_disabled,
                            check.is_not_trusted,
                            check.is_not_for_replication
                        ),
                        tx: activeTx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            ownTx?.Commit();
        }
        catch
        {
            ownTx?.Rollback();
            throw;
        }
        finally
        {
            ownTx?.Dispose();
        }

        return true;
    }

    /// <summary>
    /// Changes the data type and nullability of a column if it exists, keeping its collation.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="sqlType">The new SQL data type, including any length, precision and scale.</param>
    /// <param name="isNullable">Whether the column allows nulls afterwards.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the given type and nullability, otherwise false.</returns>
    /// <remarks>
    /// ALTER COLUMN without a COLLATE clause gives a character column the database's default collation,
    /// silently, so the column's current collation is restated. Defaults survive ALTER COLUMN on their own.
    /// </remarks>
    public override async Task<bool> AlterColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string sqlType,
        bool isNullable,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlType);

        (schemaName, tableName, columnName) = NormalizeNames(schemaName, tableName, columnName);
        var schemaQualifiedTableName = GetSchemaQualifiedIdentifierName(schemaName, tableName);

        // One query answers both whether the column exists and which collation it carries.
        var collations = await QueryAsync<string?>(
                db,
                """
                SELECT c.collation_name
                FROM sys.columns c
                WHERE c.object_id = OBJECT_ID(@table) AND c.name = @column
                """,
                new { table = schemaQualifiedTableName, column = columnName },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        if (collations.Count == 0)
        {
            return false;
        }

        var collation = collations[0];
        var baseType = sqlType.DiscardLengthPrecisionAndScaleFromSqlTypeName();
        var isCharacterType =
            baseType.Contains("char", StringComparison.OrdinalIgnoreCase)
            || baseType.Contains("text", StringComparison.OrdinalIgnoreCase);

        await ExecuteAsync(
                db,
                SqlAlterColumn(
                    schemaName,
                    tableName,
                    columnName,
                    sqlType,
                    isCharacterType && !string.IsNullOrWhiteSpace(collation) ? collation : null,
                    isNullable
                ),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Changes the data type and nullability of a column if it exists to match a column definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition to match.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the definition's type and nullability, otherwise false.</returns>
    /// <remarks>
    /// Text and dates were created as varchar and datetime up to version 0.2.0. A definition that does not say which it
    /// wants keeps the one the column has, char and nchar included, so allowing nulls does not also convert the column,
    /// which SQL Server refuses while an index covers it. State <c>isUnicode: true</c> or the type to convert it.
    /// </remarks>
    public override async Task<bool> AlterColumnIfExistsAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.GetGeneratedExpression(ProviderType) is { } expression && !string.IsNullOrWhiteSpace(column.TableName))
        {
            // Its type comes from the expression
            return await AlterGeneratedColumnIfExistsAsync(
                    db,
                    column.SchemaName,
                    column.TableName,
                    column.ColumnName,
                    expression,
                    column.IsStored,
                    column.GetGeneratedNullability(),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        // A type without a provider counts only where SQL Server has it: jsonb is left to the .NET type, as in CREATE TABLE
        var anyProviderType = column.GetProviderDataType(DbProviderType.Other);
        var statesType =
            !string.IsNullOrWhiteSpace(column.GetProviderDataType(DbProviderType.SqlServer))
            || (!string.IsNullOrWhiteSpace(anyProviderType) && IsUsableAnyProviderDataType(anyProviderType));
        var isDate = column.DotnetType?.OrUnderlyingTypeIfNullable() == typeof(DateTime) && column.Precision is null;

        if (
            !statesType
            && (column.IsUnicode is null || isDate)
            && !string.IsNullOrWhiteSpace(column.TableName)
            && !string.IsNullOrWhiteSpace(column.ColumnName)
        )
        {
            var existing = await GetColumnAsync(
                    db,
                    column.SchemaName,
                    column.TableName,
                    column.ColumnName,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            var existingType = existing?.GetProviderDataType(DbProviderType.SqlServer) ?? string.Empty;

            if (
                existingType.StartsWith("varchar", StringComparison.OrdinalIgnoreCase)
                || existingType.StartsWith("char", StringComparison.OrdinalIgnoreCase)
            )
            {
                // Models are cached and shared, so a copy says it
                column = column.Copy();
                column.IsUnicode = false;
                column.IsFixedLength |= existingType.StartsWith("char", StringComparison.OrdinalIgnoreCase);
            }
            else if (existingType.StartsWith("nchar", StringComparison.OrdinalIgnoreCase))
            {
                column = column.Copy();
                column.IsFixedLength = true;
            }
            else if (isDate && existingType.Equals(SqlServerTypes.sql_datetime, StringComparison.OrdinalIgnoreCase))
            {
                column = column.Copy();
                column.SetProviderDataType(DbProviderType.SqlServer, SqlServerTypes.sql_datetime);
            }
        }

        return await base.AlterColumnIfExistsAsync(db, column, tx, cancellationToken).ConfigureAwait(false);
    }
}
