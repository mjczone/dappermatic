using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    /// <remarks>
    /// The name of a stored collation has its schema. A declared name without a schema is the same when PostgreSQL finds the
    /// stored one without its schema too.
    /// </remarks>
    public override bool HasCollation(string collation, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(collation);
        ArgumentNullException.ThrowIfNull(stored);
        if (stored.StoredCollation is not { } existing)
        {
            return false;
        }

        var quoted = QuoteCollation(collation);
        return quoted == existing
            || (
                !QualifiedCollation().IsMatch(quoted)
                && existing.EndsWith($".{quoted}", StringComparison.Ordinal)
                && stored.GetCollation(ProviderType) != existing
            );
    }

    /// <inheritdoc/>
    /// <remarks>PostgreSQL builds the indexes again itself. It refuses while a view or a generated column uses the column.</remarks>
    protected override Task ReplaceCollationAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        string collation,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(
            db,
            SqlAlterColumn(
                table.SchemaName,
                table.TableName,
                existing.ColumnName,
                existing.GetProviderDataType(ProviderType)!,
                QuoteCollation(collation),
                null
            ),
            tx: tx,
            cancellationToken: cancellationToken
        );

    /// <summary>
    /// Quotes the name of a collation. A name with a schema already has quotes, because a name can have a dot itself, as
    /// en_US.utf8 does.
    /// </summary>
    private string QuoteCollation(string collation) =>
        !collation.StartsWith('"') ? QuoteStoredName(collation)
        : QuotedCollation().IsMatch(collation) ? collation
        : throw new ArgumentException($"{collation} is not the name of a collation.", nameof(collation));

    [GeneratedRegex("""\A"(?:[^"]|"")+"(?:\."(?:[^"]|"")+")?\z""")]
    private static partial Regex QuotedCollation();

    [GeneratedRegex("""\A"(?:[^"]|"")+"\."(?:[^"]|"")+"\z""")]
    private static partial Regex QualifiedCollation();
}
