using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesExclusionConstraintExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await GetExclusionConstraintAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false)
            is not null;

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlExclusionConstraint?> GetExclusionConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        var stored = await GetExclusionConstraintsAsync(db, schemaName, tableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        return FindExclusionConstraint(stored, constraintName);
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetExclusionConstraintNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetExclusionConstraintsAsync(
                        db,
                        schemaName,
                        tableName,
                        constraintNameFilter,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            ).Select(c => c.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlExclusionConstraint>> GetExclusionConstraintsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetExclusionConstraints(schemaName, tableName, constraintNameFilter);
        var rows = await QueryAsync<(string constraint_name, string definition)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => new DmPostgreSqlExclusionConstraint(r.constraint_name, r.definition))];
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(constraint);
        if (
            await DoesExclusionConstraintExistAsync(db, schemaName, tableName, constraint.Name, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlCreateExclusionConstraint(schemaName, tableName, constraint),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateExclusionConstraintIfNotExistsAsync(
            db,
            schemaName,
            tableName,
            new DmPostgreSqlExclusionConstraint(constraintName, definition),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(constraint);
        if (
            await GetExclusionConstraintAsync(db, schemaName, tableName, constraint.Name, tx, cancellationToken)
                .ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(
                db,
                [
                    SqlDropExclusionConstraint(schemaName, tableName, stored.Name),
                    SqlCreateExclusionConstraint(schemaName, tableName, constraint),
                ],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newConstraintName);
        RequireSupportedName("exclusion constraint", newConstraintName, tableName);

        if (
            await GetExclusionConstraintAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
                .ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameExclusionConstraint(schemaName, tableName, stored.Name, newConstraintName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetExclusionConstraintAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
                .ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlDropExclusionConstraint(schemaName, tableName, stored.Name),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Finds a constraint by its exact name, or else by the name DapperMatic gives it.
    /// </summary>
    private DmPostgreSqlExclusionConstraint? FindExclusionConstraint(
        List<DmPostgreSqlExclusionConstraint> stored,
        string constraintName
    ) => stored.Find(c => c.Name == constraintName) ?? stored.Find(c => IsNameOf(c.Name, constraintName));
}
