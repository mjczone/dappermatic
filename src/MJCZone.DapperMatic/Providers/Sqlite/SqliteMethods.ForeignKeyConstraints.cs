using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override async Task<bool> CreateForeignKeyConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null,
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

        if (sourceColumns.Length == 0)
        {
            throw new ArgumentException("At least one column must be specified.", nameof(sourceColumns));
        }

        if (string.IsNullOrWhiteSpace(referencedTableName))
        {
            throw new ArgumentException("Referenced table name is required.", nameof(referencedTableName));
        }

        if (referencedColumns.Length == 0)
        {
            throw new ArgumentException("At least one column must be specified.", nameof(referencedColumns));
        }

        if (sourceColumns.Length != referencedColumns.Length)
        {
            throw new ArgumentException(
                "The number of source columns must match the number of referenced columns.",
                nameof(referencedColumns)
            );
        }

        RequireSupportedNames(schemaName, tableName, "foreign key", constraintName, sourceColumns.Select(c => c.ColumnName));
        RequireSupportedNames(referencedSchemaName, referencedTableName, "foreign key", constraintName, referencedColumns.Select(c => c.ColumnName));

        (schemaName, tableName, constraintName) = NormalizeNames(schemaName, tableName, constraintName);

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    return table.ForeignKeyConstraints.All(x =>
                        !x.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (table, definition) =>
                    definition.AddConstraint(
                        SqlInlineForeignKeyTableConstraint(
                            table,
                            new DmForeignKeyConstraint(
                                schemaName,
                                tableName,
                                constraintName,
                                sourceColumns,
                                referencedTableName,
                                referencedColumns,
                                onDelete,
                                onUpdate,
                                referencedSchemaName
                            )
                        )
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> DropForeignKeyConstraintIfExistsAsync(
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
                    return table.ForeignKeyConstraints.Any(x =>
                        x.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)
                    );
                },
                (_, definition) => definition.DropConstraint(SqliteClauseType.ForeignKey, constraintName),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }
}
