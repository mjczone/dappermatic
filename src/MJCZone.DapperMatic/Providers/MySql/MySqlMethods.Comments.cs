using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <summary>
    /// Replaces the comment in a column definition as SHOW CREATE TABLE renders it, and leaves every other clause exactly as it
    /// was.
    /// </summary>
    /// <param name="definition">The column definition, without the column name.</param>
    /// <param name="comment">The clause with the new comment, or an empty text to remove it.</param>
    /// <returns>The restated definition.</returns>
    internal static string RestateComment(string definition, string comment)
    {
        var text = definition.Trim();
        var old = CommentClause().Match(MaskQuotedAndParenthesised(text));
        if (old.Success)
        {
            return text.Remove(old.Index, old.Length).Insert(old.Index, comment.Length == 0 ? comment : $" {comment}");
        }

        // MariaDB wants the check of a column last
        var check = CheckClause().Match(MaskQuotedAndParenthesised(text));
        return comment.Length == 0 ? text : text.Insert(check.Success ? check.Index : text.Length, $" {comment}");
    }

    /// <inheritdoc/>
    protected internal override int? GetMaxCommentLength(bool isOfColumn) => isOfColumn ? 1024 : 2048;

    /// <inheritdoc/>
    /// <remarks>A column gets a comment only with its whole definition. All comments of a table go into one statement.</remarks>
    protected override async Task SetCommentsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IReadOnlyList<DmCommentUpdate> comments,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(comments);

        // A setting of the connection decides whether a backslash in a text is an ordinary character
        var escapesBackslashes =
            comments.Any(c => c.Comment?.Contains('\\', StringComparison.Ordinal) == true)
            && (
                await ExecuteScalarAsync<string>(db, SqlGetSqlMode(), tx: tx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false)
            )?.Contains("NO_BACKSLASH_ESCAPES", StringComparison.OrdinalIgnoreCase) != true;

        var changes = new List<string>();
        foreach (var comment in comments)
        {
            var clause = SqlComment(comment.Comment, escapesBackslashes);
            if (comment.ColumnName is not { } columnName)
            {
                changes.Add(clause);
                continue;
            }

            var definition = await GetCompleteColumnDefinitionAsync(db, tableName, columnName, tx, cancellationToken)
                .ConfigureAwait(false);
            changes.Add(
                $"MODIFY COLUMN {QuoteStoredName(columnName)} {RestateComment(definition, comment.Comment is null ? string.Empty : clause)}"
            );
        }

        await ExecuteAsync(
                db,
                SqlAlterTable(schemaName, tableName, changes),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    [GeneratedRegex(@"\s+COMMENT\s+'_*'", RegexOptions.IgnoreCase)]
    private static partial Regex CommentClause();

    // Matched on text whose parentheses and quotes are masked
    [GeneratedRegex(@"\s+CHECK\s*\([_()'""`]*\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CheckClause();
}
