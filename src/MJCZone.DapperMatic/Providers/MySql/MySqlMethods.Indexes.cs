using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    private const string IndexComparisonTable = "dm_index_comparison";
    private const string ReplacementIndex = "dm_index_replacement";

    /// <inheritdoc/>
    public override async Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (index is not DmMySqlIndex own)
        {
            return await base.GetSupportedIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
        }

        ValidateIndexFeatures(own);
        var (isMariaDb, _, version) = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (own.IndexType == DmMySqlIndexType.Vector && !(isMariaDb && version >= new Version(11, 7)))
        {
            return (null, "a vector index needs MariaDB 11.7 or later");
        }

        string? hidden = null;
        if (own.IsInvisible && version < (isMariaDb ? new Version(10, 6) : new Version(8, 0)))
        {
            own = (DmMySqlIndex)own.With(own.Columns, own.IncludedColumns, own.Condition);
            own.IsInvisible = false;
            hidden = "created as one that queries use, because an invisible index needs MySQL 8.0 or MariaDB 10.6";
        }

        var (supported, note) = await base.GetSupportedIndexAsync(db, own, tx, cancellationToken).ConfigureAwait(false);
        return (supported, supported is null || hidden is null ? note : note is null ? hidden : $"{note}; {hidden}");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL and MariaDB cannot undo a drop, so one statement drops the old index and creates the new one. They also refuse to
    /// drop an index that a foreign key needs, unless the same statement creates one that can take its place. But if only the
    /// parser differs, or whether queries use the index, MySQL does nothing in one statement, and does not say so. Then the new
    /// index gets another name first.
    /// </remarks>
    protected override async Task ReplaceIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var stored =
            await GetIndexAsync(db, index.SchemaName, index.TableName, index.IndexName, tx, cancellationToken)
                .ConfigureAwait(false) as DmMySqlIndex;
        var own = index as DmMySqlIndex;
        if (stored?.IsInvisible == true == (own?.IsInvisible == true) && (stored?.Parser ?? string.Empty) == (own?.Parser ?? string.Empty))
        {
            await ExecuteAsync(db, SqlReplaceIndex(index), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        // One that an earlier call left, when the application stopped halfway
        await DropIndexIfExistsAsync(db, index.SchemaName, index.TableName, ReplacementIndex, tx, cancellationToken)
            .ConfigureAwait(false);
        var replacement = index.With(index.Columns, index.IncludedColumns, index.Condition);
        replacement.IndexName = ReplacementIndex;
        await ExecuteAsync(db, SqlCreateIndex(replacement), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(db, SqlSwapIndexes(index, ReplacementIndex), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override void ValidateExpression(string expression) => ValidateFilterCondition(expression);

    /// <inheritdoc/>
    protected override async Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // MySQL leaves out a prefix that is as long as the column. It does not rewrite the other features.
        if (!HaveSameFeatures(WithoutPrefixLengths(declared), WithoutPrefixLengths(stored)))
        {
            return false;
        }

        // A temporary table is gone with the connection, and a closed one opens for each statement
        if (db.State != ConnectionState.Open)
        {
            db.Open();
            try
            {
                return await CompareRewrittenIndexAsync(db, declared, stored, tx, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                db.Close();
            }
        }

        return await CompareRewrittenIndexAsync(db, declared, stored, tx, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool?> CompareRewrittenIndexAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // MySQL rewrites the declared index too, on an empty temporary table. The index is part of the statement that creates
        // the table, because CREATE INDEX commits the caller's transaction, even on a temporary table.
        List<(string? Expression, long PrefixLength)> rewritten = [];
        var refusal = await TryChangeAsync(
                db,
                async () =>
                {
                    await ExecuteAsync(db, SqlDropIndexComparisonTable(), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(
                            db,
                            SqlCreateIndexComparisonTable(declared, stored.SchemaName, stored.TableName),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    var keys = await QueryAsync<IndexKey>(
                            db,
                            SqlGetIndexComparison(),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    rewritten =
                    [
                        .. keys.Select(k =>
                            (
                                k.Expression is null
                                    ? null
                                    : DmOrderedColumn.FromExpression(ReadExpression(k.Expression)).Expression,
                                k.Sub_part ?? 0
                            )
                        ),
                    ];
                    await ExecuteAsync(db, SqlDropIndexComparisonTable(), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        // Without its permission for temporary tables, MySQL refuses the one without the index too
        if (
            refusal is not null
            && await TryChangeAsync(
                    db,
                    async () =>
                    {
                        await ExecuteAsync(
                                db,
                                SqlCreateIndexComparisonTable(null, stored.SchemaName, stored.TableName),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                        await ExecuteAsync(
                                db,
                                SqlDropIndexComparisonTable(),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                    },
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false)
                is not null
        )
        {
            return null;
        }

        return rewritten.SequenceEqual(
            stored.Columns.Select(
                (c, i) => (c.Expression, (long)((stored as DmMySqlIndex)?.PrefixLengths.ElementAtOrDefault(i) ?? 0))
            )
        );
    }

    private static DmIndex WithoutPrefixLengths(DmIndex index)
    {
        var copy = index.With(index.Columns, index.IncludedColumns, index.Condition);
        if (copy is DmMySqlIndex own)
        {
            own.PrefixLengths = [];
        }

        return copy;
    }

    /// <summary>
    /// Refuses what MySQL does not accept together, before anything changes, and text that could contain more than an option.
    /// </summary>
    private static void ValidateIndexFeatures(DmMySqlIndex index)
    {
        void Refuse(bool isRefused, string reason)
        {
            if (isRefused)
            {
                throw new ArgumentException($"The index '{index.IndexName}' {reason}.", nameof(index));
            }
        }

        var isOrdinary = index.IndexType == DmMySqlIndexType.Default;
        Refuse(index.PrefixLengths.Exists(l => l < 0), "has a prefix length below 0");
        Refuse(index.PrefixLengths.Count > index.Columns.Count, "has more prefix lengths than keys");
        Refuse(
            index.Columns.Where((c, i) => c.Expression is not null && index.PrefixLengths.ElementAtOrDefault(i) > 0).Any(),
            "has a prefix length for an expression"
        );
        Refuse(
            !isOrdinary && (index.IsUnique || index.PrefixLengths.Exists(l => l > 0) || index.HasExpressions),
            "has a type that cannot be unique or have expressions or prefix lengths"
        );
        Refuse(
            index.IndexType is DmMySqlIndexType.Spatial or DmMySqlIndexType.Vector && index.Columns.Count > 1,
            "has a type that can have only one column"
        );
        Refuse(
            !string.IsNullOrWhiteSpace(index.Parser) && index.IndexType != DmMySqlIndexType.FullText,
            "has a parser, which is only for a full-text index"
        );
        Refuse(!string.IsNullOrWhiteSpace(index.Parser) && !IndexParser().IsMatch(index.Parser.Trim()), "has an invalid parser");
        Refuse(
            index.Options.Count > 0 && index.IndexType != DmMySqlIndexType.Vector,
            "has options, which are only for a vector index"
        );
        Refuse(
            index.Options.Exists(o => !IndexOption().IsMatch(o.Trim())),
            "has an invalid option. Write it as distance=cosine"
        );
    }

    /// <summary>
    /// Reads what only SHOW CREATE TABLE has: the parser of a full-text index, and the options of a vector index.
    /// </summary>
    private async Task<Dictionary<string, string>> GetIndexOptionsAsync(
        IDbConnection db,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var statements = await QueryAsync<(string Table, string CreateTable)>(
                db,
                SqlShowCreateTable(tableName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return (statements.FirstOrDefault().CreateTable ?? string.Empty)
            .Split('\n')
            .Select(line => IndexLine().Match(line.Trim().TrimEnd(',')))
            .Where(m => m.Success)
            .ToDictionary(
                m => m.Groups["name"].Value.Replace("``", "`", StringComparison.Ordinal),
                m => m.Groups["options"].Value,
                StringComparer.OrdinalIgnoreCase
            );
    }

    // INFORMATION_SCHEMA and SHOW INDEX write \' for a quote
    private static string ReadExpression(string expression) => EscapedCharacter().Replace(expression, "$1");

    [GeneratedRegex(@"\\([\\'""])")]
    private static partial Regex EscapedCharacter();

    [GeneratedRegex(@"^\w+\z")]
    private static partial Regex IndexParser();

    [GeneratedRegex(@"^\w+\s*=\s*[\w.]+\z")]
    private static partial Regex IndexOption();

    [GeneratedRegex(@"^(?:FULLTEXT|VECTOR) KEY `(?<name>(?:[^`]|``)+)` \((?:`(?:[^`]|``)+`,?)+\)(?<options>.*)$")]
    private static partial Regex IndexLine();

    [GeneratedRegex(@"WITH PARSER `(?<parser>[^`]+)`")]
    private static partial Regex StoredParser();

    [GeneratedRegex(@"`(?<name>\w+)`='?(?<value>[\w.]+)'?")]
    private static partial Regex StoredOption();

    private sealed class IndexKey
    {
        public string? Expression { get; set; }

        // The name of the column in the result
        public long? Sub_part { get; set; }
    }
}
