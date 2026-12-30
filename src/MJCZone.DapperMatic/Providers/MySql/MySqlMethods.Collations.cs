using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    // DapperMatic creates every table with this one, whatever the database has
    private const string DefaultCollation = "utf8mb4_unicode_ci";

    /// <inheritdoc/>
    /// <remarks>
    /// The character set that was utf8 is utf8mb3 in later versions. MariaDB has names without a character set, such as
    /// uca1400_ai_ci.
    /// </remarks>
    public override bool HasCollation(string collation, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(collation);
        ArgumentNullException.ThrowIfNull(stored);
        var (declared, existing) = (
            NormalizeCollation(collation),
            NormalizeCollation(stored.StoredCollation ?? string.Empty)
        );
        return declared == existing
            || (
                declared.StartsWith("uca1400_", StringComparison.Ordinal)
                && existing.EndsWith($"_{declared}", StringComparison.Ordinal)
            );
    }

    /// <summary>
    /// Replaces the character set and the collation in a column definition as SHOW CREATE TABLE renders it, and leaves
    /// every other clause exactly as it was.
    /// </summary>
    /// <param name="definition">The column definition, without the column name.</param>
    /// <param name="collate">The clause with the new collation, which says the character set too.</param>
    /// <returns>The restated definition.</returns>
    internal static string RestateCollation(string definition, string collate)
    {
        var text = definition.Trim();
        var type = FindColumnType(text);
        var old = CollationClause().Match(MaskQuotedAndParenthesised(text)[type.Length..]);
        return text.Remove(type.Length, old.Length).Insert(type.Length, $" {collate}");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL compares the rows again for the unique indexes, and refuses the change for a column in a foreign key.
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
        var definition = await GetCompleteColumnDefinitionAsync(
                db,
                table.TableName,
                existing.ColumnName,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlModifyColumn(
                    table.SchemaName,
                    table.TableName,
                    existing.ColumnName,
                    RestateCollation(definition, SqlCollate(collation))
                ),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    private static string NormalizeCollation(string collation)
    {
        var name = collation.ToLowerInvariant();
        return name.StartsWith("utf8_", StringComparison.Ordinal) ? $"utf8mb3_{name[5..]}" : name;
    }

    private static bool IsUnicodeCollation(string collation) =>
        collation.StartsWith("utf", StringComparison.OrdinalIgnoreCase)
        || collation.StartsWith("ucs2_", StringComparison.OrdinalIgnoreCase)
        || collation.StartsWith("gb18030_", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\A(?:\s+CHARACTER\s+SET\s+\S+)?(?:\s+COLLATE\s+\S+)?", RegexOptions.IgnoreCase)]
    private static partial Regex CollationClause();
}
