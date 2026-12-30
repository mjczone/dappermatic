using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation of generated columns

    /// <summary>
    /// Replaces the generated columns of a model with what the database can have.
    /// </summary>
    private static async Task<DmTable> WithSupportedColumnsAsync(
        IDbConnection db,
        DmTable expected,
        DmTable actual,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var methods = Database(db);
        if (!expected.Columns.Exists(c => c.GetGeneratedExpression(methods.ProviderType) is not null))
        {
            return expected;
        }

        var columns = new List<DmColumn>();
        foreach (var column in expected.Columns)
        {
            var existing = actual.Columns.Find(c => c.ColumnName.Equals(column.ColumnName, NameComparison));
            columns.Add(
                await methods.GetSupportedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false)
            );
        }

        return expected.WithColumns(columns);
    }

    /// <summary>
    /// Finds the generated columns in the database that are calculated in another way than those of the model.
    /// </summary>
    private static async Task<List<DmGeneratedColumnUpdate>> FindChangedGeneratedColumnsAsync(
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

        var methods = Database(db);
        var changed = new List<DmGeneratedColumnUpdate>();
        foreach (var column in expected.Columns)
        {
            var existing = actual.Columns.Find(c => c.ColumnName.Equals(column.ColumnName, NameComparison));
            var expression = column.GetGeneratedExpression(methods.ProviderType);
            var existingExpression = existing?.GetGeneratedExpression(methods.ProviderType);
            if (existing is null || (expression is null && existingExpression is null))
            {
                continue;
            }

            void AddDrift(string description) =>
                drift.Add(
                    new DmSchemaDrift(
                        DmSchemaElementType.Column,
                        column.ColumnName,
                        DmGeneratedColumnUpdate.Describe(expression, column.IsStored),
                        DmGeneratedColumnUpdate.Describe(existingExpression, existing.IsStored),
                        description
                    )
                );

            if (existingExpression is null)
            {
                AddDrift(
                    $"Column '{column.ColumnName}' is an ordinary column, and generated in the model. It is not changed, because its values would be lost."
                );
                continue;
            }

            if (expression is null)
            {
                AddDrift($"Column '{column.ColumnName}' is generated, and an ordinary column in the model. It is not changed.");
                continue;
            }

            if (
                renamed.Exists(r =>
                    r.NewName.Equals(column.ColumnName, NameComparison)
                    || SqlExpressionText.Mentions(expression, r.NewName)
                    || SqlExpressionText.Mentions(existingExpression, r.OldName)
                )
            )
            {
                continue;
            }

            // The database cannot rewrite an expression with a column that it does not have yet
            var usesNewColumn = expected.Columns.Exists(c =>
                SqlExpressionText.Mentions(expression, c.ColumnName)
                && !actual.Columns.Exists(a => a.ColumnName.Equals(c.ColumnName, NameComparison))
            );
            var isSame = usesNewColumn
                ? false
                : await methods
                    .IsSameGeneratedColumnAsync(db, column, existing, tx, cancellationToken)
                    .ConfigureAwait(false);
            if (isSame is null)
            {
                AddDrift(
                    $"The expression of column '{column.ColumnName}' was not compared, because the database does not allow this user to create a temporary table."
                );
            }
            else if (isSame == false)
            {
                changed.Add(
                    new DmGeneratedColumnUpdate(
                        column.ColumnName,
                        expression,
                        column.IsStored,
                        existingExpression,
                        existing.IsStored
                    )
                );
            }
        }

        return changed;
    }

    /// <summary>
    /// Plans the change of the generated columns that differ, or reports them.
    /// </summary>
    private static List<DmGeneratedColumnUpdate> PlanGeneratedColumnUpdates(
        DmTable expected,
        List<DmGeneratedColumnUpdate> changed,
        bool updateGeneratedColumns,
        DmChangeRefusals refusals,
        HashSet<string> availableColumns,
        List<DmSchemaDrift> drift,
        List<DmSchemaAddition> blocked
    )
    {
        var updates = new List<DmGeneratedColumnUpdate>();
        foreach (var change in changed)
        {
            if (!updateGeneratedColumns)
            {
                drift.Add(
                    new DmSchemaDrift(
                        DmSchemaElementType.Column,
                        change.ColumnName,
                        DmGeneratedColumnUpdate.Describe(change.Expression, change.IsStored),
                        DmGeneratedColumnUpdate.Describe(change.ExistingExpression, change.WasStored),
                        $"Column '{change.ColumnName}' is generated from another expression, or not stored."
                    )
                );
                continue;
            }

            if (refusals.ForColumnDrop(change.ColumnName) is { } reason)
            {
                blocked.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Column,
                        change.ColumnName,
                        $"its expression cannot be changed: {reason}"
                    )
                );
                continue;
            }

            if (!IsBlockedByMissingColumn(expected, change.ColumnName, change.Expression, availableColumns, blocked))
            {
                updates.Add(change);
            }
        }

        return updates;
    }

    /// <summary>
    /// Reports a generated column whose expression uses a column that the table does not have.
    /// </summary>
    private static bool IsBlockedByMissingColumn(
        DmTable expected,
        string columnName,
        string? expression,
        HashSet<string> availableColumns,
        List<DmSchemaAddition> blocked
    ) =>
        expression is not null
        && TryBlock(
            DmSchemaElementType.Column,
            columnName,
            expected.Columns.Select(c => c.ColumnName).Where(c => SqlExpressionText.Mentions(expression, c)),
            availableColumns,
            blocked
        );

    #endregion // Reconciliation of generated columns
}
