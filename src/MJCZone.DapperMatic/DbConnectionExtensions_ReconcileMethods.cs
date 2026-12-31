using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region Reconciliation

    /// <summary>
    /// Computes the work needed to bring a table in the database in line with the model,
    /// without modifying the database.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="elements">The element kinds to consider. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to plan changes to existing columns that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A plan describing what would be created and what has drifted.</returns>
    public static Task<DmTableReconciliationPlan> GetTableReconciliationPlanAsync<T>(
        this IDbConnection db,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetTableReconciliationPlanAsync(
            typeof(T),
            elements,
            applySafeAlterations,
            applyDrops,
            replaceIndexes,
            updateGeneratedColumns,
            updateCollations,
            updateComments,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Computes the work needed to bring a table in the database in line with the model,
    /// without modifying the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="elements">The element kinds to consider. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to plan changes to existing columns that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A plan describing what would be created and what has drifted.</returns>
    public static async Task<DmTableReconciliationPlan> GetTableReconciliationPlanAsync(
        this IDbConnection db,
        Type type,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        return await db.GetTableReconciliationPlanAsync(
                DmTableFactory.GetTable(type),
                elements,
                applySafeAlterations,
                applyDrops,
                replaceIndexes,
                updateGeneratedColumns,
                updateCollations,
                updateComments,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Computes the work needed to bring a table in the database in line with the model,
    /// without modifying the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table definition the database should match.</param>
    /// <param name="elements">The element kinds to consider. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to plan changes to existing columns that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A plan describing what would be created and what has drifted.</returns>
    public static async Task<DmTableReconciliationPlan> GetTableReconciliationPlanAsync(
        this IDbConnection db,
        DmTable table,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return await db.PlanTableAsync(
                table,
                elements,
                applySafeAlterations,
                applyDrops,
                replaceIndexes,
                updateGeneratedColumns,
                updateCollations,
                updateComments,
                includeProviderElements: true,
                release: elements.HasFlag(DmReconcileElements.ProviderElements)
                && table.ProviderElements.Any(e => e.ProviderType == Database(db).ProviderType)
                    ? new DmChangeRelease(table, [], applyDrops)
                    : null,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Brings a table in the database in line with the model by creating whatever the model describes
    /// and the database is missing.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="elements">The element kinds to reconcile. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to alter existing columns in the ways that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift and left alone.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result describing what was created and what has drifted.</returns>
    /// <remarks>
    /// <para>
    /// Running reconciliation twice against an unchanged model is a no-op the second time. Nothing is dropped unless the
    /// model declares it as dropped and <paramref name="applyDrops"/> is on. Columns, constraints and indexes that exist but do not match
    /// the model are reported as drift and left untouched, except for the column changes
    /// <paramref name="applySafeAlterations"/> allows.
    /// </para>
    /// <para>
    /// When the table does not exist it is created in full, from the whole model. <paramref name="elements"/>
    /// narrows which elements may be added to a table that is already there; it does not carve up a
    /// CREATE TABLE, which would produce a table the model does not describe.
    /// </para>
    /// </remarks>
    public static Task<DmTableReconciliationResult> ReconcileTableAsync<T>(
        this IDbConnection db,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        db.ReconcileTableAsync(
            typeof(T),
            elements,
            applySafeAlterations,
            applyDrops,
            replaceIndexes,
            updateGeneratedColumns,
            updateCollations,
            updateComments,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Brings a table in the database in line with the model by creating whatever the model describes
    /// and the database is missing.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="elements">The element kinds to reconcile. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to alter existing columns in the ways that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift and left alone.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result describing what was created and what has drifted.</returns>
    /// <remarks>
    /// <para>
    /// Running reconciliation twice against an unchanged model is a no-op the second time. Nothing is dropped unless the
    /// model declares it as dropped and <paramref name="applyDrops"/> is on. Columns, constraints and indexes that exist but do not match
    /// the model are reported as drift and left untouched, except for the column changes
    /// <paramref name="applySafeAlterations"/> allows.
    /// </para>
    /// <para>
    /// When the table does not exist it is created in full, from the whole model. <paramref name="elements"/>
    /// narrows which elements may be added to a table that is already there; it does not carve up a
    /// CREATE TABLE, which would produce a table the model does not describe.
    /// </para>
    /// </remarks>
    public static async Task<DmTableReconciliationResult> ReconcileTableAsync(
        this IDbConnection db,
        Type type,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        return await db.ReconcileTableAsync(
                DmTableFactory.GetTable(type),
                elements,
                applySafeAlterations,
                applyDrops,
                replaceIndexes,
                updateGeneratedColumns,
                updateCollations,
                updateComments,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Brings a table in the database in line with the model by creating whatever the model describes
    /// and the database is missing.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table definition the database should match.</param>
    /// <param name="elements">The element kinds to reconcile. Defaults to every kind.</param>
    /// <param name="applySafeAlterations">
    /// Whether to alter existing columns in the ways that cannot lose data: a longer length, more precision, or
    /// allowing nulls. Otherwise those differences are reported as drift and left alone.
    /// </param>
    /// <param name="applyDrops">
    /// Whether to drop the elements the model declares as dropped, with the indexes and constraints that use a dropped
    /// column. Otherwise they are reported as drift.
    /// </param>
    /// <param name="replaceIndexes">
    /// Whether to replace an index that differs from the one with the same name in the model. Building an index can take a while and
    /// block writes to a large table. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateGeneratedColumns">
    /// Whether to change a generated column whose expression differs from the one in the model. The database calculates every
    /// row again when the values are stored. Otherwise the difference is reported as drift.
    /// </param>
    /// <param name="updateCollations">
    /// Whether to change the collation of a column when the model declares another one. The database builds the indexes that use
    /// the column again, and refuses the change when it makes two rows of a unique one equal. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="updateComments">
    /// Whether to change the comment of the table or a column when the model declares another one. Otherwise the difference is
    /// reported as drift.
    /// </param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result describing what was created and what has drifted.</returns>
    /// <remarks>
    /// <para>
    /// Running reconciliation twice against an unchanged model is a no-op the second time. Nothing is dropped unless the
    /// model declares it as dropped and <paramref name="applyDrops"/> is on. Columns, constraints and indexes that exist but do not match
    /// the model are reported as drift and left untouched, except for the column changes
    /// <paramref name="applySafeAlterations"/> allows.
    /// </para>
    /// <para>
    /// When the table does not exist it is created in full, from the whole model. <paramref name="elements"/>
    /// narrows which elements may be added to a table that is already there; it does not carve up a
    /// CREATE TABLE, which would produce a table the model does not describe.
    /// </para>
    /// </remarks>
    public static async Task<DmTableReconciliationResult> ReconcileTableAsync(
        this IDbConnection db,
        DmTable table,
        DmReconcileElements elements = DmReconcileElements.All,
        bool applySafeAlterations = false,
        bool applyDrops = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return await db.ReconcileTableAsync(
                table,
                elements,
                applySafeAlterations,
                applyDrops,
                providerElementsFollow: false,
                tx,
                cancellationToken,
                replaceIndexes: replaceIndexes,
                updateGeneratedColumns: updateGeneratedColumns,
                updateCollations: updateCollations,
                updateComments: updateComments
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Reconciles a table. The migrator applies the provider elements itself, once every table is there.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="elements">The kinds of element to reconcile.</param>
    /// <param name="applySafeAlterations">Whether to alter columns and provider elements that differ.</param>
    /// <param name="applyDrops">Whether to make the drops the model declares.</param>
    /// <param name="providerElementsFollow">Whether the caller applies the provider elements afterwards.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="relatedTables">Other models whose elements the caller applies again, so that they do not block a column change.</param>
    /// <param name="inTransaction">Whether the connection is in a transaction, also when <paramref name="tx"/> is null.</param>
    /// <param name="replaceIndexes">Whether to replace indexes that differ.</param>
    /// <param name="updateGeneratedColumns">Whether to change generated columns with another expression.</param>
    /// <param name="updateCollations">Whether to change columns with another collation.</param>
    /// <param name="updateComments">Whether to change comments.</param>
    /// <returns>What was done.</returns>
    internal static async Task<DmTableReconciliationResult> ReconcileTableAsync(
        this IDbConnection db,
        DmTable table,
        DmReconcileElements elements,
        bool applySafeAlterations,
        bool applyDrops,
        bool providerElementsFollow,
        IDbTransaction? tx,
        CancellationToken cancellationToken,
        IReadOnlyList<DmTable>? relatedTables = null,
        bool inTransaction = false,
        bool replaceIndexes = false,
        bool updateGeneratedColumns = false,
        bool updateCollations = false,
        bool updateComments = false
    )
    {
        var methods = Database(db);
        var ownsElements = table.ProviderElements.Any(e => e.ProviderType == methods.ProviderType);
        if (ownsElements && !providerElementsFollow && !inTransaction)
        {
            // A caller's transaction cannot use what has to be committed first
            var prepared = tx is null && (elements & (DmReconcileElements.Columns | DmReconcileElements.ProviderElements)) != 0
                ? await methods.PrepareProviderElementsAsync(db, [table], cancellationToken).ConfigureAwait(false)
                : [];

            // So that no other connection finds the table without its policies, and a failure does not leave it without them
            var reconciled = await methods
                .InTransactionAsync(
                    db,
                    tx,
                    own =>
                        db.ReconcileTableAsync(
                            table,
                            elements,
                            applySafeAlterations,
                            applyDrops,
                            providerElementsFollow,
                            own,
                            cancellationToken,
                            inTransaction: true,
                            replaceIndexes: replaceIndexes,
                            updateGeneratedColumns: updateGeneratedColumns,
                            updateCollations: updateCollations,
                            updateComments: updateComments
                        ),
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            return prepared.Count == 0
                ? reconciled
                : reconciled.With(
                    new DmProviderElementPlan { Ignored = reconciled.IgnoredProviderElements },
                    prepared: prepared.Select(p => p.Change)
                );
        }

        var appliesElements =
            !providerElementsFollow && elements.HasFlag(DmReconcileElements.ProviderElements);

        // Columns cannot be created without their types, so those do not wait for the other elements
        var before =
            ownsElements && (appliesElements || elements.HasFlag(DmReconcileElements.Columns))
                ? await methods
                    .ApplyElementsBeforeTableAsync(
                        db,
                        table,
                        providerElementsFollow || (appliesElements && applySafeAlterations),
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
                : new DmProviderElementPlan();

        // A policy keeps the database from dropping a column it uses, or changing its type. Those of the models step aside,
        // and are created again below, or by the migrator. MySQL has no transaction for that. When the change fails there, the
        // next run creates them.
        var release =
            (tx is not null || inTransaction || !methods.HasTransactionalSchemaChanges)
            && (ownsElements || relatedTables is { Count: > 0 })
            && (appliesElements || providerElementsFollow)
                ? new DmChangeRelease(table, relatedTables ?? [], applyDrops)
                : null;
        var plan = await db.PlanTableAsync(
                table,
                elements,
                applySafeAlterations,
                applyDrops,
                replaceIndexes,
                updateGeneratedColumns,
                updateCollations,
                updateComments,
                includeProviderElements: !appliesElements && !providerElementsFollow,
                release,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (plan.TableMissing)
        {
            // The filter does not apply to a table that is missing, so its columns need their types after all
            if (ownsElements && !appliesElements && !elements.HasFlag(DmReconcileElements.Columns))
            {
                before = await methods
                    .ApplyElementsBeforeTableAsync(
                        db,
                        table,
                        providerElementsFollow || applySafeAlterations,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            // CREATE TABLE fails outright when the table's schema does not exist yet.
            if (!string.IsNullOrWhiteSpace(table.SchemaName) && db.SupportsSchemas())
            {
                await db.CreateSchemaIfNotExistsAsync(table.SchemaName, tx, cancellationToken).ConfigureAwait(false);
            }

            // Those that are blocked would fail
            var leftOut = table.Indexes.FindAll(i => plan.Blocked.Any(b => b.Name == i.IndexName));
            var created = await db.CreateTableIfNotExistsAsync(
                    table.WithoutProviderElements().WithoutIndexes(leftOut),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);

            var creation = new DmTableReconciliationResult
            {
                SchemaName = table.SchemaName,
                TableName = table.TableName,
                TableCreated = created,
                Applied = created ? [new DmSchemaAddition(DmSchemaElementType.Table, table.TableName)] : [],
                Drift = plan.Drift,
                Blocked = plan.Blocked,
                ReducedIndexes = plan.ReducedIndexes,
                IgnoredIndexes = plan.IgnoredIndexes,
                ProviderElementChanges = before.Changes,
            };
            return providerElementsFollow || table.ProviderElements.Count == 0
                ? creation
                : creation.With(
                    await methods
                        .ApplyProviderElementsAsync(
                            db,
                            table,
                            applyChanges: true,
                            applySharedChanges: applySafeAlterations,
                            applyDrops,
                            tx,
                            cancellationToken
                        )
                        .ConfigureAwait(false)
                );
        }

        var released = new List<(DmTable Table, DmProviderElementChange Change)>();
        if (release is not null && plan.Renames.Count > 0)
        {
            released.AddRange(
                await methods
                    .ReleaseForRenamesAsync(
                        db,
                        table,
                        plan.Renames.FirstOrDefault(r => r.ElementType == DmSchemaElementType.Table)?.OldName ?? table.TableName,
                        release.RelatedTables,
                        [.. plan.Renames.Where(r => r.ElementType == DmSchemaElementType.Column).Select(r => r.OldName)],
                        applyDrops,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            );
        }

        // Renames come first: everything after them was planned against the table as it is once renamed. A
        // rename that fails here means the database moved since the plan was made, so nothing more is attempted.
        var renamed = new List<DmSchemaRename>();
        foreach (var rename in plan.Renames)
        {
            if (!await RenameAsync(db, table, rename, tx, cancellationToken).ConfigureAwait(false))
            {
                throw new InvalidOperationException(
                    $"Could not rename {rename}: the database no longer matches the plan. "
                        + (renamed.Count > 0 ? $"Already renamed: {string.Join(", ", renamed)}. " : string.Empty)
                        + "Nothing else was changed."
                );
            }

            renamed.Add(rename);
        }

        // An expression with a renamed column can be compared only now that the column has its new name
        var (indexReplacements, generatedColumnUpdates, drift, planBlocked) = (
            plan.IndexReplacements,
            plan.GeneratedColumnUpdates,
            plan.Drift,
            plan.Blocked
        );
        if (
            renamed.Exists(r => r.ElementType == DmSchemaElementType.Column)
            && (
                table.Indexes.Exists(ix => ix.HasRewrittenText)
                || table.Columns.Exists(c => c.GetGeneratedExpression(methods.ProviderType) is not null)
            )
        )
        {
            var again = await db.PlanTableAsync(
                    table,
                    elements,
                    applySafeAlterations,
                    applyDrops,
                    replaceIndexes,
                    updateGeneratedColumns,
                    updateCollations,
                    updateComments,
                    includeProviderElements: false,
                    release,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            indexReplacements = again.IndexReplacements;
            generatedColumnUpdates = again.GeneratedColumnUpdates;
            planBlocked =
            [
                .. plan.Blocked,
                .. again.Blocked.Where(b =>
                    b.ElementType == DmSchemaElementType.Column
                    && !plan.Blocked.Any(p => p.ElementType == b.ElementType && p.Name == b.Name)
                ),
            ];
            drift =
            [
                .. plan.Drift.Where(d => d.ElementType != DmSchemaElementType.Index),
                .. again.Drift.Where(d => d.ElementType == DmSchemaElementType.Index),
                .. again.Drift.Where(d =>
                    d.ElementType == DmSchemaElementType.Column
                    && !plan.Drift.Any(p => p.Name == d.Name && p.Description == d.Description)
                ),
            ];
        }

        if (release is not null)
        {
            List<string> columns =
            [
                .. plan.Alterations.Where(methods.NeedsRelease).Select(a => a.ColumnName),
                .. generatedColumnUpdates.Select(u => u.ColumnName),
                .. plan.CollationUpdates.Select(u => u.ColumnName),
                .. plan.Drops.Where(d => d.ElementType == DmSchemaElementType.Column).Select(d => d.Name),
            ];
            if (columns.Count > 0)
            {
                released.AddRange(
                    await methods
                        .ReleaseColumnsAsync(db, table, release.RelatedTables, columns, applyDrops, tx, cancellationToken)
                        .ConfigureAwait(false)
                );
            }
        }

        // Drops come before anything is created, since a new constraint can take the place of a dropped one.
        // A column that a generated one uses has to wait until that one has its new expression.
        var dropsAfterUpdates = plan
            .Drops.Where(d =>
                generatedColumnUpdates.Any(u =>
                    SqlExpressionText.Mentions(u.ExistingExpression, d.UsedColumn ?? d.Name)
                    && (d.UsedColumn is not null || d.ElementType == DmSchemaElementType.Column)
                )
            )
            .ToList();
        var (dropped, dropsRefused) = await DropAsync(
                db,
                table,
                [.. plan.Drops.Except(dropsAfterUpdates)],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var applied = new List<DmSchemaAddition>();

        // A Create*IfNotExistsAsync call returns false both when the element turned out to exist already
        // and when the database declined to create it. Which of the two it was is settled after the loop.
        var notCreated = new List<DmSchemaAddition>();

        async Task<bool> CreateAsync(DmSchemaAddition addition, Func<Task<bool>> create)
        {
            var created = await create().ConfigureAwait(false);
            (created ? applied : notCreated).Add(addition);
            return created;
        }

        var providerType = db.GetDbProviderType();
        var columnsAddedWithDefault = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A generated column can use any of the others, and so can the key of an auto-incremented one
        foreach (
            var column in plan
                .MissingColumns.OrderBy(c => c.GetGeneratedExpression(providerType) is not null)
                .ThenBy(c => c.IsAutoIncrement)
        )
        {
            var columnToAdd = WithoutSeparatelyPlannedConstraints(
                column,
                table.ForProvider(methods.ProviderType),
                plan
            );

            var added = await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.Column, column.ColumnName),
                    () =>
                        methods.CreateColumnOfModelAsync(
                            db,
                            columnToAdd,
                            table.ForProvider(methods.ProviderType),
                            tx,
                            cancellationToken
                        )
                )
                .ConfigureAwait(false);

            if (added && !string.IsNullOrWhiteSpace(columnToAdd.GetDefaultExpression(providerType)))
            {
                columnsAddedWithDefault.Add(column.ColumnName);
            }
        }

        // Alterations come straight after the columns, so constraints and indexes created below see each
        // column at its final size.
        var altered = new List<DmColumnAlteration>();
        var refused = new List<DmSchemaAddition>();

        foreach (var alteration in plan.Alterations)
        {
            var refusal = await TryAlterColumnAsync(db, table, alteration, tx, cancellationToken).ConfigureAwait(false);
            if (refusal is null)
            {
                altered.Add(alteration);
            }
            else
            {
                refused.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Column,
                        alteration.ColumnName,
                        $"{string.Join("; ", alteration.Changes)} refused by the database: {refusal}"
                    )
                );
            }
        }

        var updatedCollations = new List<DmCollationUpdate>();
        foreach (var update in plan.CollationUpdates)
        {
            var refusal = await methods
                .TryChangeAsync(
                    db,
                    () =>
                        methods.AlterColumnCollationIfExistsAsync(
                            db,
                            table.SchemaName,
                            table.TableName,
                            update.ColumnName,
                            update.Collation,
                            tx,
                            cancellationToken
                        ),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (refusal is null)
            {
                updatedCollations.Add(update);
            }
            else
            {
                refused.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Column,
                        update.ColumnName,
                        $"changing its collation to {update.Collation} was refused by the database: {refusal}"
                    )
                );
            }
        }

        var updatedComments = await UpdateCommentsAsync(db, methods, table, plan.CommentUpdates, refused, tx, cancellationToken)
            .ConfigureAwait(false);

        var updated = new List<DmGeneratedColumnUpdate>();
        foreach (var update in generatedColumnUpdates)
        {
            var refusal = await methods
                .TryChangeAsync(
                    db,
                    () =>
                        methods.AlterGeneratedColumnIfExistsAsync(
                            db,
                            table.SchemaName,
                            table.TableName,
                            update.ColumnName,
                            update.Expression,
                            update.IsStored,
                            table
                                .Columns.Find(c => c.ColumnName.Equals(update.ColumnName, NameComparison))
                                ?.GetGeneratedNullability(),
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
                        DmSchemaElementType.Column,
                        update.ColumnName,
                        $"changing its expression was refused by the database: {refusal}"
                    )
                );
            }
        }

        var (droppedAfterUpdates, dropsRefusedAfterUpdates) = await DropAsync(
                db,
                table,
                dropsAfterUpdates,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        dropped.AddRange(droppedAfterUpdates);
        dropsRefused.AddRange(dropsRefusedAfterUpdates);

        if (plan.MissingPrimaryKeyConstraint is { } pk)
        {
            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.PrimaryKeyConstraint, pk.ConstraintName),
                    () => methods.CreatePrimaryKeyOfModelAsync(db, pk, table, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        foreach (var uc in plan.MissingUniqueConstraints)
        {
            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.UniqueConstraint, uc.ConstraintName),
                    () => db.CreateUniqueConstraintIfNotExistsAsync(uc, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        foreach (var cc in plan.MissingCheckConstraints)
        {
            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.CheckConstraint, cc.ConstraintName),
                    () => db.CreateCheckConstraintIfNotExistsAsync(cc, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        foreach (var dc in plan.MissingDefaultConstraints)
        {
            if (columnsAddedWithDefault.Contains(dc.ColumnName))
            {
                // The column was added with its DEFAULT inline (see WithoutSeparatelyPlannedConstraints).
                // Adding the model's default as well would fail on SQL Server, where a column carries one.
                applied.Add(
                    new DmSchemaAddition(DmSchemaElementType.DefaultConstraint, dc.ConstraintName, "added with its column")
                );
                continue;
            }

            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.DefaultConstraint, dc.ConstraintName),
                    () => db.CreateDefaultConstraintIfNotExistsAsync(dc, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        var replaced = new List<DmIndexReplacement>();
        foreach (var replacement in indexReplacements)
        {
            var refusal = await methods
                .TryChangeAsync(
                    db,
                    async () =>
                    {
                        // Something else can have dropped it since the plan
                        if (
                            !await methods
                                .AlterIndexIfExistsAsync(db, replacement.Index, tx, cancellationToken)
                                .ConfigureAwait(false)
                        )
                        {
                            await methods
                                .CreateIndexIfNotExistsAsync(db, replacement.Index, tx, cancellationToken)
                                .ConfigureAwait(false);
                        }
                    },
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (refusal is null)
            {
                replaced.Add(replacement);
            }
            else
            {
                refused.Add(
                    new DmSchemaAddition(
                        DmSchemaElementType.Index,
                        replacement.Index.IndexName,
                        $"replacing it was refused by the database, so the old index is still there: {refusal}"
                    )
                );
            }
        }

        foreach (var ix in plan.MissingIndexes)
        {
            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.Index, ix.IndexName),
                    () => db.CreateIndexIfNotExistsAsync(ix, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        // Foreign keys go last so that columns added earlier in this same call are available to
        // reference, and so a failure to add one does not strand the rest of the work.
        foreach (var fk in plan.MissingForeignKeyConstraints)
        {
            await CreateAsync(
                    new DmSchemaAddition(DmSchemaElementType.ForeignKeyConstraint, fk.ConstraintName),
                    () => db.CreateForeignKeyConstraintIfNotExistsAsync(fk, tx, cancellationToken)
                )
                .ConfigureAwait(false);
        }

        var blocked = new List<DmSchemaAddition>(planBlocked);
        blocked.AddRange(refused);
        blocked.AddRange(dropsRefused);

        if (notCreated.Count > 0)
        {
            // Re-read once to tell an element that exists by now -- created concurrently, or as a side
            // effect of an earlier step -- from one the database declined. Only the latter is reported;
            // otherwise planned work would vanish from the result without a trace.
            var stillMissing = (
                await db.PlanTableAsync(
                        table,
                        elements,
                        applySafeAlterations,
                        applyDrops,
                        replaceIndexes,
                        updateGeneratedColumns,
                        updateCollations,
                        updateComments,
                        includeProviderElements: false,
                        release,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            ).Additions;

            foreach (var item in notCreated)
            {
                if (
                    stillMissing.Any(m =>
                        m.ElementType == item.ElementType && m.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    blocked.Add(
                        new DmSchemaAddition(
                            item.ElementType,
                            item.Name,
                            "the database did not create it; this server may not support it"
                        )
                    );
                }
            }
        }

        var result = new DmTableReconciliationResult
        {
            SchemaName = table.SchemaName,
            TableName = table.TableName,
            TableCreated = false,
            Applied = applied,
            Altered = altered,
            Renamed = renamed,
            Dropped = dropped,
            ReplacedIndexes = replaced,
            UpdatedGeneratedColumns = updated,
            UpdatedCollations = updatedCollations,
            UpdatedComments = updatedComments,
            ReducedIndexes = plan.ReducedIndexes,
            IgnoredIndexes = plan.IgnoredIndexes,
            Drift = drift,
            Blocked = blocked,
            IgnoredProviderElements = plan.IgnoredProviderElements,
            ProviderElementChanges = before.Changes,
            ReleasedProviderElements = [.. released.Where(r => ReferenceEquals(r.Table, table)).Select(r => r.Change)],
            ReleasedElsewhere = [.. released.Where(r => !ReferenceEquals(r.Table, table))],
        };
        // A table that could not be created or renamed has nothing to apply them to
        return appliesElements && !blocked.Any(b => b.ElementType == DmSchemaElementType.Table)
            ? result.With(
                await methods
                    .ApplyProviderElementsAsync(
                        db,
                        table,
                        applySafeAlterations,
                        applySafeAlterations,
                        applyDrops,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            )
            : result;
    }

    /// <summary>
    /// Computes a plan, with or without the provider elements. Reconciliation leaves them out when it applies them itself.
    /// </summary>
    private static async Task<DmTableReconciliationPlan> PlanTableAsync(
        this IDbConnection db,
        DmTable table,
        DmReconcileElements elements,
        bool applySafeAlterations,
        bool applyDrops,
        bool replaceIndexes,
        bool updateGeneratedColumns,
        bool updateCollations,
        bool updateComments,
        bool includeProviderElements,
        DmChangeRelease? release,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        RefuseContradictoryDrops(table);

        // What the model declares, as far as this database can have it
        var (expected, reducedIndexes, unsupportedIndexes) = await WithSupportedIndexesAsync(
                db,
                table,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var actual = await Database(db).GetTableAsync(db, table.SchemaName, table.TableName, tx, cancellationToken)
            .ConfigureAwait(false);

        var renames = new List<DmSchemaRename>();
        var drift = new List<DmSchemaDrift>();
        var blocked = new List<DmSchemaAddition>();
        var doNotAdd = new HashSet<(DmSchemaElementType, string)>();

        if (table.PreviousNames.Count > 0)
        {
            var found = new List<string>();
            foreach (var previous in table.PreviousNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (
                    !previous.Equals(table.TableName, StringComparison.OrdinalIgnoreCase)
                    && await db.DoesTableExistAsync(table.SchemaName, previous, tx, cancellationToken)
                        .ConfigureAwait(false)
                )
                {
                    found.Add(previous);
                }
            }

            if (actual is not null)
            {
                foreach (var previous in found)
                {
                    drift.Add(
                        new DmSchemaDrift(
                            DmSchemaElementType.Table,
                            previous,
                            "absent",
                            "present",
                            $"Table '{previous}' is a previous name of '{table.TableName}', which also exists, so nothing was renamed."
                        )
                    );
                }
            }
            else if (found.Count > 1)
            {
                // Creating the table would make a third copy, and picking one to rename would be a guess.
                return new DmTableReconciliationPlan
                {
                    SchemaName = table.SchemaName,
                    TableName = table.TableName,
                    Elements = elements,
                    Blocked =
                    [
                        new DmSchemaAddition(
                            DmSchemaElementType.Table,
                            table.TableName,
                            $"it exists under more than one previous name ({string.Join(", ", found)}); rename one by hand"
                        ),
                    ],
                };
            }
            else if (found.Count == 1)
            {
                actual = await Database(db)
                    .GetTableAsync(db, table.SchemaName, found[0], tx, cancellationToken)
                    .ConfigureAwait(false);

                // The rename is planned for any filter but None: the alternative, creating the table afresh,
                // would leave the data behind under the old name.
                if (elements != DmReconcileElements.None)
                {
                    renames.Add(new DmSchemaRename(DmSchemaElementType.Table, found[0], table.TableName));
                }
            }
        }

        if (actual is null)
        {
            Database(db).RequireSupportedNames(expected);

            return new DmTableReconciliationPlan
            {
                SchemaName = table.SchemaName,
                TableName = table.TableName,
                TableMissing = true,
                Elements = elements,
                ReducedIndexes = reducedIndexes,
                IgnoredIndexes = table.GetIndexesForOthers(Database(db).ProviderType),
                Blocked = unsupportedIndexes,
                IgnoredProviderElements =
                [
                    .. table.ProviderElements.Where(e => e.ProviderType != Database(db).ProviderType),
                ],
            };
        }

        // Asked for only when the plan can hold a rename or an alteration, since it costs queries.
        var refusals =
            applySafeAlterations
            || renames.Count > 0
            || (applyDrops && table.DroppedColumns.Count > 0)
            || (
                updateGeneratedColumns
                && table.Columns.Any(c => c.GetGeneratedExpression(Database(db).ProviderType) is not null)
            )
            || (updateCollations && table.Columns.Any(c => c.GetCollation(Database(db).ProviderType) is not null))
            || table.Columns.Any(c => c.PreviousNames.Count > 0)
                ? await Database(db).GetChangeRefusalsAsync(db, actual, release, tx, cancellationToken).ConfigureAwait(false)
                : DmChangeRefusals.None;

        if (renames.Count > 0 && refusals.ForTableRename() is { } reason)
        {
            return new DmTableReconciliationPlan
            {
                SchemaName = table.SchemaName,
                TableName = table.TableName,
                Elements = elements,
                Blocked =
                [
                    new DmSchemaAddition(
                        DmSchemaElementType.Table,
                        table.TableName,
                        $"it cannot be renamed from '{actual.TableName}': {reason}"
                    ),
                ],
            };
        }

        var drops = await ResolveDropsAsync(
                db,
                table,
                actual,
                applyDrops,
                updateGeneratedColumns && elements.HasFlag(DmReconcileElements.Columns),
                renames.Count > 0 || actual.TableName.Equals(table.TableName, NameComparison),
                refusals,
                drift,
                blocked,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var elementPlan = new DmProviderElementPlan();
        if (includeProviderElements)
        {
            var included = elements.HasFlag(DmReconcileElements.ProviderElements);
            elementPlan = await Database(db)
                .GetProviderElementPlanAsync(
                    db,
                    table,
                    actual.TableName,
                    applySafeAlterations && included,
                    applyDrops && included,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            drift.AddRange(elementPlan.Drift);
            if (!included)
            {
                drift.AddRange(
                    elementPlan.Changes.Select(c => new DmSchemaDrift(
                        DmSchemaElementType.ProviderElement,
                        c.Name,
                        "present",
                        "absent",
                        $"The {c.Kind} '{c.Name}' is in the model but does not exist as declared."
                    ))
                );
            }
        }

        actual.TableName = table.TableName;
        ResolveRenames(db, expected, actual, elements, Database(db), refusals, renames, blocked, doNotAdd);
        expected = await WithSupportedColumnsAsync(db, expected, actual, tx, cancellationToken).ConfigureAwait(false);
        var changedGeneratedColumns = await FindChangedGeneratedColumnsAsync(
                db,
                expected,
                actual,
                renames,
                drift,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (elements.HasFlag(DmReconcileElements.Indexes))
        {
            blocked.AddRange(unsupportedIndexes);
        }

        var changedIndexes = await FindChangedIndexesAsync(db, expected, actual, renames, drift, tx, cancellationToken)
            .ConfigureAwait(false);
        var keysInUse = changedIndexes.Exists(r => r.Existing.IsUnique)
            ? await GetForeignKeysToAsync(db, table.SchemaName, actual, tx, cancellationToken).ConfigureAwait(false)
            : [];

        // Check constraints the server cannot hold are blocked up front rather than planned. The provider
        // declines to create them (MySQL before 8.0.16 has none), so planning them would report the same
        // work as outstanding on every run.
        var supportsCheckConstraints =
            !elements.HasFlag(DmReconcileElements.CheckConstraints)
            || table.CheckConstraints.Count == 0
            || await db.SupportsCheckConstraintsAsync(tx, cancellationToken).ConfigureAwait(false);

        var plan = BuildPlan(
            db,
            expected,
            actual,
            elements,
            applySafeAlterations,
            supportsCheckConstraints,
            Database(db),
            refusals,
            renames,
            drops,
            drift,
            blocked,
            doNotAdd,
            elementPlan,
            changedIndexes,
            keysInUse,
            reducedIndexes,
            elements.HasFlag(DmReconcileElements.Indexes) ? table.GetIndexesForOthers(Database(db).ProviderType) : [],
            replaceIndexes,
            changedGeneratedColumns,
            updateGeneratedColumns,
            updateCollations,
            updateComments
        );

        RequireSupportedNames(Database(db), plan);
        return plan;
    }

    /// <summary>
    /// Throws when a plan would create something, or give it a new name, with characters that DapperMatic does not support.
    /// </summary>
    /// <param name="methods">The database provider.</param>
    /// <param name="plan">The plan.</param>
    /// <remarks>What exists as declared is not checked, so a model can describe a table that has such names.</remarks>
    private static void RequireSupportedNames(IDatabaseMethods methods, DmTableReconciliationPlan plan)
    {
        foreach (var rename in plan.Renames)
        {
            methods.RequireSupportedName(GetKindName(rename.ElementType), rename.NewName, plan.TableName);
        }

        methods.RequireSupportedNames(
            new DmTable(
                plan.SchemaName,
                plan.TableName,
                [.. plan.MissingColumns],
                plan.MissingPrimaryKeyConstraint,
                [.. plan.MissingCheckConstraints],
                [.. plan.MissingDefaultConstraints],
                [.. plan.MissingUniqueConstraints],
                [.. plan.MissingForeignKeyConstraints],
                [.. plan.MissingIndexes, .. plan.IndexReplacements.Select(r => r.Index)]
            )
        );
    }

    private static string GetKindName(DmSchemaElementType elementType) =>
        elementType switch
        {
            DmSchemaElementType.Table => "table",
            DmSchemaElementType.Column => "column",
            DmSchemaElementType.PrimaryKeyConstraint => "primary key",
            DmSchemaElementType.UniqueConstraint => "unique constraint",
            DmSchemaElementType.CheckConstraint => "check constraint",
            DmSchemaElementType.DefaultConstraint => "default constraint",
            DmSchemaElementType.Index => "index",
            DmSchemaElementType.ForeignKeyConstraint => "foreign key",
            _ => "element",
        };

    /// <summary>
    /// Makes one planned rename.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table being reconciled. A table rename is planned first, so by the time a column
    /// or constraint is renamed the table already has this name.</param>
    /// <param name="rename">The rename to make.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the element was renamed; false if it was not found under its old name, or the new name was taken.</returns>
    private static Task<bool> RenameAsync(
        IDbConnection db,
        DmTable table,
        DmSchemaRename rename,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        rename.ElementType switch
        {
            DmSchemaElementType.Table => db.RenameTableIfExistsAsync(
                table.SchemaName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            DmSchemaElementType.Column => db.RenameColumnIfExistsAsync(
                table.SchemaName,
                table.TableName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            DmSchemaElementType.Index => db.RenameIndexIfExistsAsync(
                table.SchemaName,
                table.TableName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            DmSchemaElementType.UniqueConstraint => db.RenameUniqueConstraintIfExistsAsync(
                table.SchemaName,
                table.TableName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            DmSchemaElementType.CheckConstraint => db.RenameCheckConstraintIfExistsAsync(
                table.SchemaName,
                table.TableName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            DmSchemaElementType.ForeignKeyConstraint => db.RenameForeignKeyConstraintIfExistsAsync(
                table.SchemaName,
                table.TableName,
                rename.OldName,
                rename.NewName,
                tx,
                cancellationToken
            ),
            _ => throw new InvalidOperationException($"{rename.ElementType} cannot be renamed."),
        };

    /// <summary>
    /// Applies one column alteration, turning a refusal by the database into a reason instead of an exception.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table being reconciled.</param>
    /// <param name="alteration">The alteration to apply.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Null when the column was altered, otherwise the database's reason for refusing.</returns>
    /// <remarks>
    /// <para>
    /// Providers refuse some alterations that are safe for the data: PostgreSQL will not change the type of a
    /// column a view depends on, and SQL Server will not resize an indexed decimal column. Those are reported
    /// as blocked, like any other element the database will not take, rather than failing the whole run.
    /// </para>
    /// </remarks>
    private static Task<string?> TryAlterColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumnAlteration alteration,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        Database(db)
            .TryChangeAsync(
                db,
                () =>
                    db.AlterColumnIfExistsAsync(
                        table.SchemaName,
                        table.TableName,
                        alteration.ColumnName,
                        alteration.SqlType,
                        alteration.IsNullable,
                        tx,
                        cancellationToken
                    ),
                tx,
                cancellationToken
            );

    /// <summary>
    /// Returns the column to add, minus the column-level constraints this plan creates separately under
    /// the model's own names.
    /// </summary>
    /// <param name="column">The model's column.</param>
    /// <param name="table">The model.</param>
    /// <param name="plan">The plan being applied.</param>
    /// <returns>The column itself when nothing needs removing, otherwise a copy.</returns>
    /// <remarks>
    /// <para>
    /// Adding a column also creates the constraints its flags imply -- index, unique, check, foreign key,
    /// default -- under names generated from the table and column. When the model names one of those
    /// elements explicitly, the plan creates it a second time under that name, because existence is
    /// checked by name: two indexes or two foreign keys over one column. Leaving the flag off the column
    /// means each element is created once, under the model's name.
    /// </para>
    /// <para>
    /// A default stays on a NOT NULL column: the DEFAULT has to be part of the ADD COLUMN for the column to
    /// be added to a table that already has rows. The model's column itself is never modified, because
    /// <see cref="DmTableFactory"/> caches it and shares it process-wide.
    /// </para>
    /// </remarks>
    private static DmColumn WithoutSeparatelyPlannedConstraints(
        DmColumn column,
        DmTable table,
        DmTableReconciliationPlan plan
    )
    {
        bool IsThisColumn(string? name) =>
            name is not null && name.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase);

        bool IsOnlyThisColumn(List<DmOrderedColumn> columns) =>
            columns.Count == 1 && IsThisColumn(columns[0].ColumnName);

        var plannedIndex = plan.MissingIndexes.FirstOrDefault(ix => IsOnlyThisColumn(ix.Columns));
        var uniqueIsPlanned = plan.MissingUniqueConstraints.Any(uc => IsOnlyThisColumn(uc.Columns));
        var foreignKeyIsPlanned = plan.MissingForeignKeyConstraints.Any(fk => IsOnlyThisColumn(fk.SourceColumns));
        var checkIsPlanned = plan.MissingCheckConstraints.Any(cc => IsThisColumn(cc.ColumnName));
        var defaultIsPlanned =
            column.IsNullable && plan.MissingDefaultConstraints.Any(dc => IsThisColumn(dc.ColumnName));

        // The index that comes with a column is a plain one, which cannot take the place of these
        plannedIndex ??= table.Indexes.Find(ix =>
            IsOnlyThisColumn(ix.Columns)
            && (ix.Condition is not null || ix.IncludedColumns.Count > 0 || ix.ProviderType is not null)
        );

        if (plannedIndex is null && !uniqueIsPlanned && !foreignKeyIsPlanned && !checkIsPlanned && !defaultIsPlanned)
        {
            return column;
        }

        var copy = column.Copy();

        if (plannedIndex is not null)
        {
            copy.IsIndexed = false;

            // A unique index also sets IsUnique, which without IsIndexed would add a unique constraint.
            if (plannedIndex is { IsUnique: true, Condition: null })
            {
                copy.IsUnique = false;
            }
        }

        if (uniqueIsPlanned)
        {
            copy.IsUnique = false;
        }

        if (foreignKeyIsPlanned)
        {
            copy.IsForeignKey = false;
        }

        if (checkIsPlanned)
        {
            copy.CheckExpression = null;
            copy.CheckExpressionFunc = null;
        }

        if (defaultIsPlanned)
        {
            copy.DefaultExpression = null;
            copy.DefaultExpressionFunc = null;
        }

        return copy;
    }

    #endregion // Reconciliation
}
