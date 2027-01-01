using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool SupportsPrimaryKeyNames => true;

    /// <summary>
    /// Checks if a primary key constraint exists on the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint exists, otherwise false.</returns>
    public virtual async Task<bool> DoesPrimaryKeyConstraintExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await GetPrimaryKeyConstraintAsync(db, schemaName, tableName, tx, cancellationToken)
                .ConfigureAwait(false) != null;
    }

    /// <summary>
    /// Creates a primary key constraint if it does not already exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="constraint">The primary key constraint details.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public virtual async Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync(
        IDbConnection db,
        DmPrimaryKeyConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await CreatePrimaryKeyConstraintIfNotExistsAsync(
                db,
                constraint.SchemaName,
                constraint.TableName,
                constraint.ConstraintName,
                [.. constraint.Columns],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a primary key constraint if it does not already exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columns">The columns that make up the primary key.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public virtual Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] columns,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreatePrimaryKeyAsync(db, schemaName, tableName, constraintName, columns, "PRIMARY KEY", tx, cancellationToken);

    /// <summary>
    /// Gets the primary key constraint for the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The primary key constraint, or null if it does not exist.</returns>
    public virtual async Task<DmPrimaryKeyConstraint?> GetPrimaryKeyConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);

        if (table?.PrimaryKeyConstraint is null)
        {
            return null;
        }

        return table.PrimaryKeyConstraint;
    }

    /// <summary>
    /// Drops the primary key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was dropped, otherwise false.</returns>
    public virtual async Task<bool> DropPrimaryKeyConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var primaryKeyConstraint = await GetPrimaryKeyConstraintAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(primaryKeyConstraint?.ConstraintName))
        {
            return false;
        }

        var sql = SqlDropPrimaryKeyConstraint(schemaName, tableName, primaryKeyConstraint.ConstraintName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenamePrimaryKeyConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newConstraintName);
        RequireSupportedName("primary key", newConstraintName, tableName);

        if (!SupportsPrimaryKeyNames)
        {
            return false;
        }

        var stored = await GetPrimaryKeyConstraintAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);

        if (
            string.IsNullOrWhiteSpace(stored?.ConstraintName)
            || stored.ConstraintName.Equals(NormalizeName(newConstraintName), StringComparison.Ordinal)
        )
        {
            return false;
        }

        await RenamePrimaryKeyConstraintAsync(
                db,
                schemaName,
                tableName,
                stored.ConstraintName,
                newConstraintName,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Renames a primary key constraint that is known to exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="storedConstraintName">The current name, exactly as it is stored.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// There is no portable statement for this, so every provider that keeps the name overrides it.
    /// </remarks>
    protected virtual Task RenamePrimaryKeyConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string storedConstraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        throw new NotSupportedException($"Renaming a primary key is not implemented for {ProviderType}.");
    }

    /// <summary>
    /// Creates a primary key if the table has none.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columns">The columns that make up the primary key.</param>
    /// <param name="primaryKey">The words that make a constraint a primary key.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key was created, otherwise false.</returns>
    protected async Task<bool> CreatePrimaryKeyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] columns,
        string primaryKey,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        if (string.IsNullOrWhiteSpace(constraintName))
        {
            throw new ArgumentException("Constraint name is required.", nameof(constraintName));
        }

        if (columns.Length == 0)
        {
            throw new ArgumentException("At least one column must be specified.", nameof(columns));
        }

        RequireSupportedNames(schemaName, tableName, "primary key", constraintName, columns.Select(c => c.ColumnName));

        if (
            await DoesPrimaryKeyConstraintExistAsync(db, schemaName, tableName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        var supportsOrderedKeysInConstraints = await SupportsOrderedKeysInConstraintsAsync(db, tx, cancellationToken)
            .ConfigureAwait(false);

        var sql = SqlAlterTableAddPrimaryKeyConstraint(
            schemaName,
            tableName,
            constraintName,
            columns,
            supportsOrderedKeysInConstraints,
            primaryKey
        );

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }
}
