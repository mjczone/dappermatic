using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        DmIndex index,
        bool isConcurrent,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(index);
        if (!isConcurrent)
        {
            return await CreateIndexIfNotExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
        }

        if (tx is not null)
        {
            throw new ArgumentException("PostgreSQL cannot build an index concurrently in a transaction.", nameof(tx));
        }

        RequireSupportedNames(index.SchemaName, index.TableName, "index", index.IndexName);

        // An earlier build that failed leaves an index that no query uses
        await DropIncompleteIndexAsync(db, index, cancellationToken).ConfigureAwait(false);
        if (
            await DoesIndexExistAsync(
                    db,
                    index.SchemaName,
                    index.TableName,
                    index.IndexName,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false)
            || await ResolveIndexAsync(db, index, null, cancellationToken).ConfigureAwait(false) is not { } supported
        )
        {
            return false;
        }

        try
        {
            await ExecuteAsync(db, SqlCreateIndexConcurrently(supported), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbException) when (db.State == ConnectionState.Open)
        {
            await DropIncompleteIndexAsync(db, index, cancellationToken).ConfigureAwait(false);
            throw;
        }

        return true;
    }

    /// <inheritdoc/>
    public override async Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (index is DmPostgreSqlIndex own)
        {
            ValidateIndexFeatures(own);
            if (
                own.NullsNotDistinct
                && await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false) < new Version(15, 0)
            )
            {
                return (
                    null,
                    "NULLS NOT DISTINCT needs PostgreSQL 15 or later, and without it the index would accept rows that the model refuses"
                );
            }
        }

        return await base.GetSupportedIndexAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // PostgreSQL rewrites the declared index too, on an empty temporary table. It has the name of the real one, which an
        // expression can use.
        async Task<bool?> CompareAsync(IDbTransaction? transaction)
        {
            Task<string?> TryAsync(string sql) =>
                TryChangeAsync(
                    db,
                    () => ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken),
                    transaction,
                    cancellationToken
                );

            var refusal = await TryAsync(
                    SqlCreateComparisonTable(stored.SchemaName, stored.TableName, stored.TableName)
                )
                .ConfigureAwait(false);
            if (refusal is not null)
            {
                return null;
            }

            var index = declared.With(declared.Columns, [], declared.Condition);
            index.SchemaName = TemporarySchema;
            index.TableName = stored.TableName;
            var rewritten = await TryAsync(SqlCreateIndex(index)).ConfigureAwait(false) is null
                ? await ReadIndexesAsync(
                        db,
                        SqlGetIndexes("schemas.oid = pg_catalog.pg_my_temp_schema() AND tables.relname = @TableName"),
                        new { stored.TableName },
                        transaction,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
                : [];
            await TryAsync(SqlDropTable(TemporarySchema, stored.TableName)).ConfigureAwait(false);

            return rewritten.Count == 1
                && HaveSameExpressions(rewritten[0], stored)
                && HaveSameFeatures(rewritten[0], stored);
        }

        return InTransactionAsync(db, tx, CompareAsync, commit: false, cancellationToken);
    }

    private async Task<List<DmIndex>> ReadIndexesAsync(
        IDbConnection db,
        string sql,
        object parameters,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var results = await QueryAsync<(
            string schema_name,
            string table_name,
            string index_name,
            bool is_unique,
            bool is_key,
            string? column_name,
            string? expression,
            bool is_descending,
            string? condition,
            string method,
            string? operator_class,
            string? collation,
            string? nulls_order,
            bool nulls_not_distinct,
            string? options,
            string? other_features
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. results
                .GroupBy(r => (r.schema_name, r.table_name, r.index_name))
                .Select(g =>
                {
                    var first = g.First();
                    var keys = g.Where(r => r.is_key).ToList();
                    var index = new DmPostgreSqlIndex(
                        g.Key.schema_name,
                        g.Key.table_name,
                        g.Key.index_name,
                        [
                            .. keys.Select(r =>
                            {
                                var order = r.is_descending ? DmColumnOrder.Descending : DmColumnOrder.Ascending;
                                return r.column_name is null
                                    ? DmOrderedColumn.FromExpression(r.expression!, order)
                                    : new DmOrderedColumn(r.column_name, order);
                            }),
                        ],
                        first.is_unique,
                        first.method == "btree" ? null : first.method
                    )
                    {
                        IncludedColumns = [.. g.Where(r => !r.is_key).Select(r => r.column_name!)],
                        Condition = first.condition is { } condition ? SqlExpressionText.StripParentheses(condition) : null,
                        OperatorClasses = ForKeys(keys.ConvertAll(r => r.operator_class)),
                        Collations = ForKeys(keys.ConvertAll(r => r.collation)),
                        NullsOrders = keys.Exists(r => r.nulls_order is not null)
                            ?
                            [
                                .. keys.Select(r =>
                                    r.nulls_order switch
                                    {
                                        "first" => DmPostgreSqlNullsOrder.First,
                                        "last" => DmPostgreSqlNullsOrder.Last,
                                        _ => DmPostgreSqlNullsOrder.Default,
                                    }
                                ),
                            ]
                            : [],
                        NullsNotDistinct = first.nulls_not_distinct,
                        Options = [.. first.options?.Split(", ") ?? []],
                        OtherFeatures = first.other_features,
                    };

                    // An index that every database can have is not one for PostgreSQL only
                    return index.GetFeatures().Any() ? index : index.ToShared();
                }),
        ];
    }

    private static List<string?> ForKeys(List<string?> values) => values.TrueForAll(v => v is null) ? [] : values;

    private async Task DropIncompleteIndexAsync(IDbConnection db, DmIndex index, CancellationToken cancellationToken)
    {
        var (sql, parameters) = SqlIsIndexIncomplete(index.SchemaName, index.TableName, index.IndexName);
        if (await ExecuteScalarAsync<bool>(db, sql, parameters, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            await ExecuteAsync(
                    db,
                    SqlDropIndexConcurrently(index.SchemaName, index.IndexName),
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }
    }

    // These are written into the statement as they are. A collation is quoted instead.
    private static void ValidateIndexFeatures(DmPostgreSqlIndex index)
    {
        static void Require(string? value, Regex pattern, string kind)
        {
            if (!string.IsNullOrWhiteSpace(value) && !pattern.IsMatch(value.Trim()))
            {
                throw new ArgumentException($"'{value}' is not a valid {kind} of a PostgreSQL index.", nameof(index));
            }
        }

        Require(index.Method, IndexMethod(), "method");
        index.OperatorClasses.ForEach(c => Require(c, OperatorClass(), "operator class"));
        foreach (var option in index.Options)
        {
            if (!IndexOption().IsMatch(option.Trim()))
            {
                throw new ArgumentException(
                    $"'{option}' is not a valid option of a PostgreSQL index. Write it as fillfactor=70.",
                    nameof(index)
                );
            }
        }

        var most = Math.Max(index.OperatorClasses.Count, Math.Max(index.Collations.Count, index.NullsOrders.Count));
        if (most > index.Columns.Count)
        {
            throw new ArgumentException(
                $"The index '{index.IndexName}' has {index.Columns.Count} keys, but an operator class, a collation or an order of nulls for {most}.",
                nameof(index)
            );
        }
    }

    [GeneratedRegex(@"^[A-Za-z_]\w*\z")]
    private static partial Regex IndexMethod();

    [GeneratedRegex(@"^[A-Za-z_]\w*(\.[A-Za-z_]\w*)?\s*(\(\s*\w+\s*=\s*[\w.+-]+(\s*,\s*\w+\s*=\s*[\w.+-]+)*\s*\))?\z")]
    private static partial Regex OperatorClass();

    [GeneratedRegex(@"^\w+(\s*=\s*[\w.+-]+)?\z")]
    private static partial Regex IndexOption();
}
