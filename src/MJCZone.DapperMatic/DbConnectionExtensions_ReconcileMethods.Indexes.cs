using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation of indexes

    /// <summary>
    /// Replaces the indexes of a model with those that the database can have.
    /// </summary>
    /// <returns>
    /// The model, the indexes that lose a part, and the indexes that are not created at all.
    /// </returns>
    private static async Task<(
        DmTable Table,
        List<DmSchemaAddition> Reduced,
        List<DmSchemaAddition> Unsupported
    )> WithSupportedIndexesAsync(
        IDbConnection db,
        DmTable table,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var supported = new List<DmIndex>();
        var reduced = new List<DmSchemaAddition>();
        var unsupported = new List<DmSchemaAddition>();
        table = table.ForProvider(Database(db).ProviderType);
        foreach (var declared in table.Indexes)
        {
            DmIndex? index;
            string? note;
            try
            {
                var keys = DmOrderedColumn.ToIndexKeys(declared.Columns, table.Columns.Select(c => c.ColumnName));
                (index, note) = await Database(db)
                    .GetSupportedIndexAsync(
                        db,
                        declared.With(keys, declared.IncludedColumns, declared.Condition),
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }
            catch (ArgumentException exception)
            {
                unsupported.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Index,
                        declared.IndexName,
                        $"DapperMatic does not accept it: {exception.Message}"
                    )
                );
                continue;
            }

            if (index is null)
            {
                unsupported.Add(
                    new DmSchemaAddition(DmSchemaElementType.Index, declared.IndexName, note) { Unsupported = true }
                );
                continue;
            }

            supported.Add(index);
            if (note is not null)
            {
                reduced.Add(new DmSchemaAddition(DmSchemaElementType.Index, declared.IndexName, note));
            }
        }

        return (table.WithIndexes(supported), reduced, unsupported);
    }

    /// <summary>
    /// Finds the indexes in the database that differ from the one with the same name in the model.
    /// </summary>
    private static async Task<List<DmIndexReplacement>> FindChangedIndexesAsync(
        IDbConnection db,
        DmTable expected,
        DmTable actual,
        List<DmSchemaRename> renames,
        List<DmSchemaDrift> drift,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // The model has the new name of a column, and the database still has the old one, so expressions with it are not
        // comparable yet. Reconciliation compares them again after the renames.
        var renamed = renames.Where(r => r.ElementType == DmSchemaElementType.Column).ToList();

        var changed = new List<DmIndexReplacement>();
        foreach (var index in expected.Indexes)
        {
            var existing = actual.Indexes.Find(i => i.IndexName.Equals(index.IndexName, NameComparison));
            if (
                existing is null
                || (
                    existing.HasRewrittenText
                    && index.HasRewrittenText
                    && renamed.Exists(r => index.Uses(r.NewName) || existing.Uses(r.OldName))
                )
            )
            {
                continue;
            }

            // The database cannot rewrite an expression with a column that it does not have yet
            var usesNewColumn = expected.Columns.Exists(c =>
                index.HasRewrittenText
                && index.Uses(c.ColumnName)
                && !actual.Columns.Exists(a => a.ColumnName.Equals(c.ColumnName, NameComparison))
            );
            var isSame = usesNewColumn
                ? false
                : await Database(db).IsSameIndexAsync(db, index, existing, tx, cancellationToken).ConfigureAwait(false);
            if (isSame is null)
            {
                drift.Add(
                    new DmSchemaDrift(
                        DmSchemaElementType.Index,
                        index.IndexName,
                        index.ToString(),
                        existing.ToString(),
                        $"Index '{index.IndexName}' was not compared, because the database does not allow this user to create a temporary table."
                    )
                );
            }
            else if (isSame == false)
            {
                changed.Add(new DmIndexReplacement(index, existing));
            }
        }

        return changed;
    }

    /// <summary>
    /// Plans the replacement of the indexes that differ, or reports them.
    /// </summary>
    private static List<DmIndexReplacement> PlanReplacements(
        List<DmIndexReplacement> changed,
        List<ForeignKeyReference> keysInUse,
        bool replaceIndexes,
        List<DmSchemaDrift> drift,
        List<DmSchemaAddition> blocked
    )
    {
        var replacements = new List<DmIndexReplacement>();
        foreach (var change in changed)
        {
            var (index, existing) = (change.Index, change.Existing);
            // A replacement would lose what the model does not say
            var kept = existing.OtherFeatures is { } other
                    ? $" It is not replaced, because a model cannot describe all of it: {other}."
                : index.ProviderType is null && existing.ProviderType is { } provider
                    ? $" It is not replaced, because the model does not say what it has only on {provider}:"
                        + $" {existing.DescribeFeatures()}. Declare the index for {provider} to change that."
                : null;
            if (!replaceIndexes || kept is not null)
            {
                drift.Add(
                    new DmSchemaDrift(
                        DmSchemaElementType.Index,
                        index.IndexName,
                        index.ToString(),
                        existing.ToString(),
                        $"Index '{index.IndexName}' {DescribeDifference(index, existing)}."
                            + kept
                    )
                );
                continue;
            }

            // Checked here because a database may not refuse: SQLite does not while foreign keys are off
            var reference =
                existing.IsUnique
                && !(index is { IsUnique: true, Condition: null } && SameColumnSet(index.Columns, existing.Columns))
                    ? keysInUse.Find(r => SameColumnSet(r.ForeignKey.ReferencedColumns, existing.Columns))
                    : null;
            if (reference is not null)
            {
                blocked.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Index,
                        index.IndexName,
                        $"it cannot be replaced: {reference} needs it"
                    )
                );
                continue;
            }

            replacements.Add(change);
        }

        return replacements;
    }

    private static string DescribeDifference(DmIndex index, DmIndex existing)
    {
        return !SameOrderedColumns(index.Columns, existing.Columns) ? "covers different columns"
            : index.IsUnique != existing.IsUnique ? "uniqueness differs"
            : index.Condition != existing.Condition ? "has a different condition"
            : !index.IncludedColumns.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(existing.IncludedColumns)
                ? "has different included columns"
            : !index.GetFeatures().SequenceEqual(existing.GetFeatures()) ? "has different options"
            : "has a different order";
    }

    #endregion // Reconciliation of indexes
}
