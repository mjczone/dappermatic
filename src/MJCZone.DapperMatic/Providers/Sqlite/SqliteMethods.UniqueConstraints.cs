using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override async Task<bool> CreateUniqueConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] columns,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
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

        RequireSupportedNames(schemaName, tableName, "unique constraint", constraintName, columns.Select(c => c.ColumnName));

        if (
            await DoesUniqueConstraintExistAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        (_, tableName, constraintName) = NormalizeNames(schemaName, tableName, constraintName);

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    return table.UniqueConstraints.All(uc =>
                        !uc.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (table, definition) =>
                    definition.AddConstraint(
                        SqlInlineUniqueTableConstraint(
                            table,
                            new DmUniqueConstraint(schemaName, tableName, constraintName, columns),
                            supportsOrderedKeysInConstraints: true
                        )
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> DropUniqueConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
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

        if (
            !await DoesUniqueConstraintExistAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    return table.UniqueConstraints.Any(uc =>
                        uc.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (_, definition) => definition.DropConstraint(SqliteClauseType.Unique, constraintName),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }
}
