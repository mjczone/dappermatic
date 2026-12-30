using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    /// <remarks>
    /// The type of a computed column comes from its expression, and so does whether it allows nulls, unless it is persisted.
    /// </remarks>
    public override async Task<DmColumn> GetSupportedColumnAsync(
        IDbConnection db,
        DmColumn column,
        DmColumn? existing = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        column = await base.GetSupportedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false);
        if (column.GetGeneratedExpression(ProviderType) is null)
        {
            return column;
        }

        if (column.GetCollation(ProviderType) is not null)
        {
            throw new ArgumentException(
                $"Column '{column.ColumnName}' is generated, and SQL Server takes its collation from the expression. Write "
                    + "COLLATE in the expression instead.",
                nameof(column)
            );
        }

        var supported = column.Copy();
        (supported.Length, supported.Precision, supported.Scale) = (null, null, null);
        supported.IsNullable =
            !(column.IsStored && (!column.IsNullable || column.IsPrimaryKey)) && (existing?.IsNullable ?? true);
        return supported;
    }

    /// <inheritdoc/>
    protected override async Task<bool?> HasSameGeneratedExpressionAsync(
        IDbConnection db,
        string expression,
        DmColumn stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // The database of temporary tables does not have the functions of the application
        if (WithoutBrackets(expression) == WithoutBrackets(stored.GeneratedExpression!))
        {
            return true;
        }

        var table = await GetTableAsync(db, stored.SchemaName, stored.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        var columns = (table?.Columns ?? [])
            .Select(c => c.ColumnName)
            .Where(c => SqlExpressionText.Mentions(expression, c))
            .ToList();

        // SQL Server rewrites the declared expression too, on an empty temporary table. A refusal, such as one of a function
        // of the application, leaves that table behind.
        string? rewritten = null;
        await TryChangeAsync(
                db,
                async () =>
                {
                    await ExecuteAsync(db, SqlDropComparisonTables(), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    rewritten = await ExecuteScalarAsync<string>(
                            db,
                            SqlRewriteGeneratedExpression(stored.SchemaName, stored.TableName, columns, expression),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return rewritten is null ? null : SqlExpressionText.StripParentheses(rewritten) == stored.GeneratedExpression;
    }

    /// <inheritdoc/>
    protected override async Task<List<string>> GetOtherColumnFeaturesAsync(
        IDbConnection db,
        DmColumn column,
        bool isDropped,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetOtherColumnFeatures(column.SchemaName, column.TableName, column.ColumnName, isDropped);
        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>SQL Server ends the caller's transaction when it refuses to drop a column, so that is looked for first.</remarks>
    protected override async Task ReplaceGeneratedColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(existing);
        var refusals = await GetChangeRefusalsAsync(db, table, null, tx, cancellationToken).ConfigureAwait(false);
        if (refusals.ForColumnDrop(existing.ColumnName) is { } reason)
        {
            throw new ChangeRefusedException(
                $"Column '{existing.ColumnName}' of table '{table.TableName}' must be dropped and added again to change it, and "
                    + $"SQL Server refuses that: {reason}."
            );
        }

        await base.ReplaceGeneratedColumnAsync(db, table, existing, column, tx, cancellationToken).ConfigureAwait(false);
    }

    private static string WithoutBrackets(string expression) =>
        SqlToken()
            .Replace(SqlExpressionText.StripParentheses(expression), m => m.Value[0] == '[' ? m.Value[1..^1] : m.Value);
}
