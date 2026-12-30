using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool SupportsComments => true;

    /// <inheritdoc/>
    public virtual async Task<bool> AlterTableCommentIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !SupportsComments
            || await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false)
                is not { } table
        )
        {
            return false;
        }

        await UpdateCommentAsync(db, table, null, comment, table.Comment, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AlterColumnCommentIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        var table = SupportsComments
            ? await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false)
            : null;
        var column = table?.Columns.Find(c => c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
        if (column is null)
        {
            return false;
        }

        await UpdateCommentAsync(db, table!, column.ColumnName, comment, column.Comment, tx, cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Gets the longest comment that the database keeps.
    /// </summary>
    /// <param name="isOfColumn">Whether it is the comment of a column, rather than of a table.</param>
    /// <returns>The number of characters, or null if there is no limit.</returns>
    protected internal virtual int? GetMaxCommentLength(bool isOfColumn) => null;

    /// <summary>
    /// Sets comments of one table and its columns.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The name of the table, as the database has it.</param>
    /// <param name="comments">The comments, with the names of the columns as the database has them.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual async Task SetCommentsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IReadOnlyList<DmCommentUpdate> comments,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(comments);
        foreach (var comment in comments)
        {
            var (sql, parameters) = SqlSetComment(schemaName, tableName, comment.ColumnName, comment.Comment);
            await ExecuteAsync(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sets the comments of a new table or new columns.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tableComment">The comment of the table, or null.</param>
    /// <param name="columns">The new columns.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected async Task CreateCommentsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? tableComment,
        IEnumerable<DmColumn> columns,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        List<DmCommentUpdate> comments =
        [
            new(null, tableComment, null),
            .. columns.Select(c => new DmCommentUpdate(NormalizeName(c.ColumnName), c.Comment, null)),
        ];
        comments.RemoveAll(c => string.IsNullOrEmpty(c.Comment));
        if (SupportsComments && comments.Count > 0)
        {
            await SetCommentsAsync(db, schemaName, tableName, comments, tx, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task UpdateCommentAsync(
        IDbConnection db,
        DmTable table,
        string? columnName,
        string? comment,
        string? existing,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        comment = string.IsNullOrEmpty(comment) ? null : comment;
        if (comment != existing)
        {
            await SetCommentsAsync(
                    db,
                    table.SchemaName,
                    table.TableName,
                    [new DmCommentUpdate(columnName, comment, existing)],
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }
    }
}
