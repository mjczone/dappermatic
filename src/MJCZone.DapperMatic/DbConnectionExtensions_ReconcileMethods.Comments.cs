using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation of comments

    /// <summary>
    /// Plans the change of the comments that differ from the model, or reports them. A table or column of the model without a
    /// comment is not compared.
    /// </summary>
    private static List<DmCommentUpdate> PlanCommentUpdates(
        DmTable expected,
        DmTable actual,
        bool updateComments,
        DmReconcileElements elements,
        IDatabaseMethods methods,
        List<DmSchemaDrift> drift
    )
    {
        var updates = new List<DmCommentUpdate>();
        if (!methods.SupportsComments)
        {
            return updates;
        }

        void Compare(string? columnName, string? declared, string? existing, bool isIncluded)
        {
            var comment = string.IsNullOrEmpty(declared) ? null : declared;
            if (declared is null || comment == existing)
            {
                return;
            }

            if (updateComments && isIncluded)
            {
                updates.Add(new DmCommentUpdate(columnName, comment, existing));
                return;
            }

            drift.Add(
                new DmSchemaDrift(
                    columnName is null ? DmSchemaElementType.Table : DmSchemaElementType.Column,
                    columnName ?? expected.TableName,
                    $"comment {DmCommentUpdate.Describe(comment)}",
                    $"comment {DmCommentUpdate.Describe(existing)}",
                    columnName is null
                        ? $"Table '{expected.TableName}' has another comment."
                        : $"Column '{columnName}' has another comment."
                )
            );
        }

        Compare(null, expected.Comment, actual.Comment, elements != DmReconcileElements.None);
        foreach (var column in expected.Columns)
        {
            if (actual.Columns.Find(c => c.ColumnName.Equals(column.ColumnName, NameComparison)) is { } existing)
            {
                Compare(
                    column.ColumnName,
                    column.Comment,
                    existing.Comment,
                    elements.HasFlag(DmReconcileElements.Columns)
                );
            }
        }

        return updates;
    }

    /// <summary>
    /// Changes the planned comments. What the database refuses is added to the refused changes.
    /// </summary>
    private static async Task<List<DmCommentUpdate>> UpdateCommentsAsync(
        IDbConnection db,
        IDatabaseMethods methods,
        DmTable table,
        IReadOnlyList<DmCommentUpdate> updates,
        List<DmSchemaAddition> refused,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var updated = new List<DmCommentUpdate>();
        foreach (var update in updates)
        {
            var refusal = await methods
                .TryChangeAsync(
                    db,
                    () =>
                        update.ColumnName is { } columnName
                            ? methods.AlterColumnCommentIfExistsAsync(
                                db,
                                table.SchemaName,
                                table.TableName,
                                columnName,
                                update.Comment,
                                tx,
                                cancellationToken
                            )
                            : methods.AlterTableCommentIfExistsAsync(
                                db,
                                table.SchemaName,
                                table.TableName,
                                update.Comment,
                                tx,
                                cancellationToken
                            ),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (refusal is null)
            {
                updated.Add(update);
            }
            else
            {
                refused.Add(
                    new DmSchemaAddition(
                        update.ColumnName is null ? DmSchemaElementType.Table : DmSchemaElementType.Column,
                        update.ColumnName ?? table.TableName,
                        $"changing its comment was refused by the database: {refusal}"
                    )
                );
            }
        }

        return updated;
    }

    #endregion // Reconciliation of comments
}
