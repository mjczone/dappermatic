using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override async Task<bool> CreateCheckConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? columnName,
        string constraintName,
        string expression,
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

        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new ArgumentException("Expression is required.", nameof(expression));
        }

        RequireSupportedNames(schemaName, tableName, "check constraint", constraintName);

        (_, tableName, constraintName) = NormalizeNames(schemaName, tableName, constraintName);

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    if (!string.IsNullOrWhiteSpace(columnName))
                    {
                        return table.CheckConstraints.All(x =>
                                !x.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                            )
                            && table.CheckConstraints.All(x =>
                                string.IsNullOrWhiteSpace(x.ColumnName)
                                || !x.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
                            );
                    }
                    return table.CheckConstraints.All(x =>
                        !x.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (table, definition) =>
                    definition.AddConstraint(
                        SqlInlineCheckTableConstraint(
                            table,
                            new DmCheckConstraint(schemaName, tableName, columnName, constraintName, expression)
                        )
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> DropCheckConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        (schemaName, tableName, constraintName) = NormalizeNames(schemaName, tableName, constraintName);

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    return table.CheckConstraints.Any(x =>
                        x.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (_, definition) => definition.DropConstraint(SqliteClauseType.Check, constraintName),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }
}
