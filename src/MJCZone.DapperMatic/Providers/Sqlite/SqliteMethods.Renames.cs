using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    /// <remarks>
    /// SQLite cannot rename an index, so it is dropped and created again with the same definition, inside one
    /// transaction so the table is never left without it.
    /// </remarks>
    protected override async Task RenameIndexAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        string newIndexName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetIndexStatement(indexName);
        await InTransactionAsync(
                db,
                tx,
                async own =>
                {
                    var statement =
                        await ExecuteScalarAsync<string>(
                                db,
                                sql,
                                parameters,
                                tx: own,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false)
                        ?? throw new InvalidOperationException(
                            $"Index '{indexName}' on '{tableName}' could not be read."
                        );
                    await DropIndexIfExistsAsync(db, schemaName, tableName, indexName, own, cancellationToken)
                        .ConfigureAwait(false);
                    return await ExecuteAsync(
                            db,
                            SqlCreateRenamedIndex(statement, newIndexName),
                            tx: own,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>SQLite keeps constraints in the table definition, so the table is rebuilt with the new name.</remarks>
    protected override Task RenamePrimaryKeyConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string storedConstraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        AlterTableUsingRecreateTableStrategyAsync(
            db,
            schemaName,
            tableName,
            table => table.PrimaryKeyConstraint is not null,
            (_, definition) =>
                definition.RenameConstraint(
                    SqliteClauseType.PrimaryKey,
                    storedConstraintName,
                    QuoteName(newConstraintName)
                ),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    /// <remarks>SQLite keeps constraints in the table definition, so the table is rebuilt with the new name.</remarks>
    protected override Task RenameUniqueConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        RenameConstraintInTableAsync(
            db,
            schemaName,
            tableName,
            table => table.UniqueConstraints,
            SqliteClauseType.Unique,
            constraintName,
            newConstraintName,
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    /// <remarks>SQLite keeps constraints in the table definition, so the table is rebuilt with the new name.</remarks>
    protected override Task RenameCheckConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        RenameConstraintInTableAsync(
            db,
            schemaName,
            tableName,
            table => table.CheckConstraints,
            SqliteClauseType.Check,
            constraintName,
            newConstraintName,
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    /// <remarks>SQLite keeps constraints in the table definition, so the table is rebuilt with the new name.</remarks>
    protected override Task RenameForeignKeyConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        RenameConstraintInTableAsync(
            db,
            schemaName,
            tableName,
            table => table.ForeignKeyConstraints,
            SqliteClauseType.ForeignKey,
            constraintName,
            newConstraintName,
            tx,
            cancellationToken
        );

    private async Task RenameConstraintInTableAsync<TConstraint>(
        IDbConnection db,
        string? schemaName,
        string tableName,
        Func<DmTable, List<TConstraint>> constraintsOf,
        SqliteClauseType type,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
        where TConstraint : DmConstraint
    {
        await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                    constraintsOf(table)
                        .Any(c => c.ConstraintName.Equals(constraintName, StringComparison.OrdinalIgnoreCase)),
                (_, definition) => definition.RenameConstraint(type, constraintName, QuoteName(newConstraintName)),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }
}
