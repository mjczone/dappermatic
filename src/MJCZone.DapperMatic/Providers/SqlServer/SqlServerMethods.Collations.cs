using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    /// <remarks>
    /// SQL Server refuses another collation while anything uses the column. It ends the caller's transaction for some of these
    /// errors, so what is known to fail is looked for first.
    /// </remarks>
    protected override async Task ReplaceCollationAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        string collation,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var refusals = await GetChangeRefusalsAsync(db, table, null, tx, cancellationToken).ConfigureAwait(false);
        if (refusals.ForCollation(existing.ColumnName) is { } reason)
        {
            throw new ChangeRefusedException(
                $"The collation of column '{existing.ColumnName}' of table '{table.TableName}' cannot be changed: {reason}."
            );
        }

        var uniques = table
            .UniqueConstraints.Select(uc => new DmIndex(
                uc.SchemaName,
                uc.TableName,
                uc.ConstraintName,
                [.. uc.Columns],
                true
            ))
            .Concat(table.Indexes.Where(ix => ix.IsUnique))
            .Where(ix =>
                ix.Columns.Exists(c => c.ColumnName.Equals(existing.ColumnName, StringComparison.OrdinalIgnoreCase))
            );
        foreach (var unique in uniques)
        {
            var hasDuplicates = await ExecuteScalarAsync<int>(
                    db,
                    SqlHasDuplicates(unique, existing.ColumnName, collation),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            if (hasDuplicates == 1)
            {
                throw new DuplicateRowsException(
                    $"With the collation {collation}, some rows have the same values in the columns of '{unique.IndexName}', "
                        + "which is unique."
                );
            }
        }

        await WithoutDependentsAsync(
                db,
                table,
                existing,
                isDropped: false,
                own =>
                    ExecuteAsync(
                        db,
                        SqlAlterColumn(
                            table.SchemaName,
                            table.TableName,
                            existing.ColumnName,
                            existing.GetProviderDataType(ProviderType)!,
                            collation,
                            existing.IsNullable
                        ),
                        tx: own,
                        cancellationToken: cancellationToken
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }
}
