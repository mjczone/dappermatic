using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation of collations

    /// <summary>
    /// Plans the change of the columns that have another collation than the model declares, or reports them. A column of the
    /// model without a collation is not compared.
    /// </summary>
    private static List<DmCollationUpdate> PlanCollationUpdates(
        DmTable expected,
        DmTable actual,
        bool updateCollations,
        IDatabaseMethods methods,
        DmChangeRefusals refusals,
        List<DmSchemaRename> renames,
        List<DmSchemaDrift> drift,
        List<DmSchemaAddition> blocked
    )
    {
        var updates = new List<DmCollationUpdate>();
        foreach (var column in expected.Columns)
        {
            var existing = actual.Columns.Find(c => c.ColumnName.Equals(column.ColumnName, NameComparison));
            if (
                existing is null
                || column.GetCollation(methods.ProviderType) is not { } collation
                || methods.HasCollation(collation, existing)
            )
            {
                continue;
            }

            var update = new DmCollationUpdate(
                column.ColumnName,
                collation,
                existing.GetCollation(methods.ProviderType) ?? existing.StoredCollation
            );
            if (!updateCollations)
            {
                drift.Add(
                    new DmSchemaDrift(
                        DmSchemaElementType.Column,
                        column.ColumnName,
                        update.Collation,
                        update.ExistingCollation ?? "(none)",
                        $"Column '{column.ColumnName}' has another collation."
                    )
                );
                continue;
            }

            // The refusals know the column by its name in the database, before any rename this plan makes
            var nameInDatabase =
                renames
                    .Find(r =>
                        r.ElementType == DmSchemaElementType.Column
                        && r.NewName.Equals(column.ColumnName, NameComparison)
                    )
                    ?.OldName ?? column.ColumnName;
            if (refusals.ForCollation(nameInDatabase) is { } reason)
            {
                blocked.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Column,
                        column.ColumnName,
                        $"its collation cannot be changed: {reason}"
                    )
                );
                continue;
            }

            updates.Add(update);
        }

        return updates;
    }

    #endregion // Reconciliation of collations
}
