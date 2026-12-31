using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    private const string ColumnComparisonTable = "dm_column_comparison";

    /// <inheritdoc/>
    public override async Task<DmColumn> GetSupportedColumnAsync(
        IDbConnection db,
        DmColumn column,
        DmColumn? existing = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        column = await base.GetSupportedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false);
        if (
            column.GetGeneratedExpression(ProviderType) is null
            || column.IsNullable
            || !(await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false)).IsMariaDb
        )
        {
            return column;
        }

        // MariaDB does not accept NOT NULL for a generated column
        var supported = column.Copy();
        supported.IsNullable = true;
        return supported;
    }

    /// <summary>
    /// Replaces the expression in the definition of a generated column, as SHOW CREATE TABLE writes it.
    /// </summary>
    /// <param name="definition">The definition, without the column name.</param>
    /// <param name="expression">The new expression.</param>
    /// <param name="isStored">Whether the values are stored.</param>
    /// <returns>The new definition.</returns>
    internal static string RestateGeneratedExpression(string definition, string expression, bool isStored)
    {
        var generated = FindGeneratedClause(definition);
        return $"{definition[..generated.Index]}GENERATED ALWAYS AS ({expression}) {(isStored ? "STORED" : "VIRTUAL")}"
            + definition[(generated.Index + generated.Length)..];
    }

    /// <summary>
    /// Reads the expression from the definition of a generated column, as SHOW CREATE TABLE writes it.
    /// </summary>
    /// <param name="definition">The definition, without the column name.</param>
    /// <returns>The expression, without the parentheses around it.</returns>
    /// <remarks>
    /// The server writes a quote in a text as \' in every mode, but does not accept that in every mode. It always accepts ''.
    /// </remarks>
    internal static string ReadGeneratedExpression(string definition)
    {
        var expression = FindGeneratedClause(definition).Groups["expression"];
        return SqlExpressionText.StripParentheses(
            EscapeInText()
                .Replace(
                    definition.Substring(expression.Index, expression.Length),
                    m =>
                        m.Value switch
                        {
                            "\\'" => "''",
                            "\\\"" => "\"",
                            _ => m.Value,
                        }
                )
        );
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
        var otherColumns = (
            await GetColumnNamesAsync(db, stored.SchemaName, stored.TableName, null, tx, cancellationToken)
                .ConfigureAwait(false)
        )
            .Where(c => !c.Equals(stored.ColumnName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var complete = await GetCompleteColumnDefinitionAsync(
                db,
                stored.TableName,
                stored.ColumnName,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        // Without what follows the expression: MySQL asks for a default when the column is NOT NULL here
        var generated = FindGeneratedClause(complete);
        var end = generated.Index + generated.Length;
        var definition = complete[..end];

        // MySQL rewrites the declared expression too, on an empty temporary table
        async Task<string?> RewriteAsync(string text)
        {
            string? rewritten = null;
            await TryChangeAsync(
                    db,
                    async () =>
                    {
                        await ExecuteAsync(
                                db,
                                SqlDropColumnComparisonTable(),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                        await ExecuteAsync(
                                db,
                                SqlCreateColumnComparisonTable(
                                    stored.SchemaName,
                                    stored.TableName,
                                    stored.ColumnName,
                                    RestateGeneratedExpression(definition, text, stored.IsStored),
                                    otherColumns
                                ),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                        rewritten = ReadGeneratedExpression(
                            await GetCompleteColumnDefinitionAsync(
                                    db,
                                    ColumnComparisonTable,
                                    stored.ColumnName,
                                    tx,
                                    cancellationToken
                                )
                                .ConfigureAwait(false)
                        );
                        await ExecuteAsync(
                                db,
                                SqlDropColumnComparisonTable(),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                    },
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            return rewritten;
        }

        if (await RewriteAsync(expression).ConfigureAwait(false) is { } declared)
        {
            return declared == stored.GeneratedExpression;
        }

        // Without its permission for temporary tables, MySQL refuses the one with the stored expression too
        return await RewriteAsync(stored.GeneratedExpression!).ConfigureAwait(false) is null ? null : false;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// MODIFY COLUMN changes the expression, but not whether the values are stored. For that, one statement drops the column
    /// and adds it again in the same place.
    /// </remarks>
    protected override async Task ReplaceGeneratedColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var name = existing.ColumnName;
        RequireNoForeignKey(table, name);
        var definition = RestateGeneratedExpression(
            await GetCompleteColumnDefinitionAsync(db, table.TableName, name, tx, cancellationToken).ConfigureAwait(false),
            column.GetGeneratedExpression(ProviderType)!,
            column.IsStored
        );

        string sql;
        if (existing.IsStored == column.IsStored)
        {
            // MariaDB looks at the check constraints of a column whose values are not stored only when it copies the table
            var isChecked = table.CheckConstraints.Exists(c => SqlExpressionText.Mentions(c.Expression, name));
            sql =
                SqlModifyColumn(table.SchemaName, table.TableName, name, definition)
                + (isChecked ? ", ALGORITHM=COPY" : string.Empty);
        }
        else
        {
            var indexes = table.Indexes.FindAll(i => i.Uses(name));

            // MySQL drops a check on only this column without a word
            var lost = table
                .CheckConstraints.Where(c => SqlExpressionText.Mentions(c.Expression, name))
                .Select(c => $"check constraint '{c.ConstraintName}'")
                .Concat(
                    indexes.Where(i => i.OtherFeatures is not null).Select(i => $"index '{i.IndexName}' with {i.OtherFeatures}")
                )
                .ToList();
            if (lost.Count > 0)
            {
                throw new ChangeRefusedException(
                    $"Column '{name}' of table '{table.TableName}' must be dropped and added again to store its values, and "
                        + $"DapperMatic cannot add this again: {string.Join(", ", lost)}."
                );
            }

            var position = table.Columns.IndexOf(existing);
            sql = SqlReplaceGeneratedColumn(
                table.SchemaName,
                table.TableName,
                name,
                definition,
                position == 0 ? null : table.Columns[position - 1].ColumnName,
                indexes
            );
        }

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static Match FindGeneratedClause(string definition) =>
        GeneratedClause().Match(MaskQuotedAndParenthesised(definition)) is { Success: true } match
            ? match
            : throw new InvalidOperationException($"Cannot find the expression in the column definition '{definition}'.");

    [GeneratedRegex(@"\b(?:VIRTUAL|STORED|PERSISTENT)(?: GENERATED)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex GeneratedColumn();

    [GeneratedRegex(@"\\.", RegexOptions.Singleline)]
    private static partial Regex EscapeInText();

    // Matched on text whose parentheses and quotes are masked, so that the first closing one ends the expression
    [GeneratedRegex(
        @"(?:GENERATED\s+ALWAYS\s+)?AS\s*(?<expression>\([_()'""`]*\))\s*(?:VIRTUAL|STORED|PERSISTENT)",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex GeneratedClause();
}
