using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool HasSameAutoIncrement(DmColumn declared, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);
        var (start, step) = GetSupportedAutoIncrement(declared.AutoIncrementStart, declared.AutoIncrementStep);
        return declared.IsAutoIncrement == stored.IsAutoIncrement
            && (start is null || start == (stored.AutoIncrementStart ?? 1))
            && (step is null || step == (stored.AutoIncrementStep ?? 1));
    }

    /// <summary>
    /// Gets the start and the step that an auto-incremented column of this database can have.
    /// </summary>
    /// <param name="start">The declared start, or null.</param>
    /// <param name="step">The declared step, or null.</param>
    /// <returns>Both, each null when it is not declared or not supported.</returns>
    protected internal virtual (long? Start, long? Step) GetSupportedAutoIncrement(long? start, long? step) =>
        (start, step);

    /// <summary>
    /// Finds why a table of this database cannot have a column that is auto-incremented.
    /// </summary>
    /// <param name="table">The table, with or without the column.</param>
    /// <param name="column">The auto-incremented column.</param>
    /// <returns>The reason, or null if it can.</returns>
    protected internal virtual string? DescribeAutoIncrementRefusal(DmTable table, DmColumn column) => null;

    /// <summary>
    /// Determines whether another column of a table is auto-incremented.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column.</param>
    /// <returns>True if there is another one.</returns>
    protected static bool HasOtherAutoIncrement(DmTable table, DmColumn column)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(column);
        return table.Columns.Exists(c =>
            c.IsAutoIncrement && !c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)
        );
    }

    /// <summary>
    /// Does what the definition of a new auto-incremented column cannot do. It runs after the constraints and indexes exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="column">The column, as <see cref="GetSupportedColumnAsync"/> returns it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task CompleteAutoIncrementAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.CompletedTask;

    /// <summary>
    /// Throws when a table of this database cannot have a column that is auto-incremented.
    /// </summary>
    /// <param name="table">The table, with or without the column.</param>
    /// <param name="column">The column.</param>
    /// <exception cref="ChangeRefusedException">The table cannot have the column.</exception>
    protected void RequireSupportedAutoIncrement(DmTable table, DmColumn column)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(column);
        if (column.IsAutoIncrement && DescribeAutoIncrementRefusal(table, column) is { } reason)
        {
            throw new ChangeRefusedException(
                $"Column '{column.ColumnName}' of table '{table.TableName}' cannot be auto-incremented: {reason}."
            );
        }
    }

    /// <summary>
    /// Sets the start and the step of a column that was read, and leaves out those that every new column has.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="start">The start in the database, or null.</param>
    /// <param name="step">The step in the database, or null.</param>
    protected static void SetStoredAutoIncrement(DmColumn column, long? start, long? step)
    {
        ArgumentNullException.ThrowIfNull(column);
        column.AutoIncrementStart = start == 1 ? null : start;
        column.AutoIncrementStep = step == 1 ? null : step;
    }

    /// <summary>
    /// Determines if a column should be marked as auto-increment based on various indicators.
    /// </summary>
    /// <param name="column">The column to check.</param>
    /// <param name="providerSpecificMetadata">Provider-specific metadata that might indicate auto-increment (e.g., is_identity, extra field).</param>
    /// <param name="sqlTypeName">The SQL type name of the column.</param>
    /// <returns>True if the column should be marked as auto-increment, false otherwise.</returns>
    protected virtual bool DetermineIsAutoIncrement(
        DmColumn column,
        object? providerSpecificMetadata = null,
        string? sqlTypeName = null
    )
    {
        // 1. Check if already explicitly set
        if (column.IsAutoIncrement)
        {
            return true;
        }

        // 2. Check SQL type name for common auto-increment patterns
        if (!string.IsNullOrWhiteSpace(sqlTypeName))
        {
            var sqlTypeDescriptor = new SqlTypeDescriptor(sqlTypeName);
            if (sqlTypeDescriptor.IsAutoIncrementing == true)
            {
                return true;
            }

            // Additional patterns not caught by SqlTypeDescriptor
            var lowerTypeName = sqlTypeName.ToLowerInvariant();
            if (
                lowerTypeName.Contains("identity", StringComparison.OrdinalIgnoreCase)
                || lowerTypeName.Contains("autoincrement", StringComparison.OrdinalIgnoreCase)
                || lowerTypeName.Contains("auto_increment", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        // 3. Check provider data type from column
        var providerDataType = column.GetProviderDataType(ProviderType);
        if (!string.IsNullOrWhiteSpace(providerDataType))
        {
            var lowerProviderType = providerDataType.ToLowerInvariant();
            if (
                lowerProviderType.Contains("serial", StringComparison.OrdinalIgnoreCase)
                || lowerProviderType.Contains("identity", StringComparison.OrdinalIgnoreCase)
                || lowerProviderType.Contains("autoincrement", StringComparison.OrdinalIgnoreCase)
                || lowerProviderType.Contains("auto_increment", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        // 4. Check type map for auto-increment flag
        try
        {
            var dotnetTypeDescriptor = GetDotnetTypeOfStoredColumn(providerDataType ?? sqlTypeName ?? string.Empty);

            if (dotnetTypeDescriptor?.IsAutoIncrementing == true)
            {
                return true;
            }
        }
        catch (ArgumentException)
        {
            // Type mapping might fail for custom types, continue with other checks
        }

        // 5. Provider-specific checks (to be overridden by providers)
        if (providerSpecificMetadata != null)
        {
            return CheckProviderSpecificAutoIncrement(providerSpecificMetadata);
        }

        return false;
    }

    /// <summary>
    /// Checks provider-specific metadata for auto-increment indicators.
    /// Override this method in provider implementations to handle provider-specific logic.
    /// </summary>
    /// <param name="metadata">Provider-specific metadata object.</param>
    /// <returns>True if the metadata indicates auto-increment, false otherwise.</returns>
    protected virtual bool CheckProviderSpecificAutoIncrement(object metadata)
    {
        // Base implementation - providers should override this
        return false;
    }
}
