using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool RefusesChangesUnderViews => false;

    /// <inheritdoc/>
    public virtual bool HasTransactionalSchemaChanges => true;

    /// <summary>
    /// Gets a value indicating whether a refused schema change leaves the connection usable without a savepoint.
    /// </summary>
    protected virtual bool SurvivesRefusalWithoutSavepoint => false;

    /// <inheritdoc/>
    public virtual Task<bool> CreateProviderObjectIfNotExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException($"{ProviderType} has no {providerObject?.Kind}.");

    /// <inheritdoc/>
    public virtual Task<bool> UpdateProviderObjectIfExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException($"{ProviderType} has no {providerObject?.Kind}.");

    /// <inheritdoc/>
    public virtual Task<bool> DropProviderObjectIfExistsAsync(
        IDbConnection db,
        string kind,
        string? schemaName,
        string objectName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException($"{ProviderType} has no {kind}.");

    /// <inheritdoc/>
    public virtual Task<IReadOnlyList<DmReleasedView>> ReleaseViewsAsync(
        IDbConnection db,
        string? schemaName,
        string relationName,
        IReadOnlyCollection<string>? columnNames,
        IReadOnlyCollection<(string? SchemaName, string ViewName)> views,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<DmReleasedView>>([]);

    /// <inheritdoc/>
    public virtual Task RestoreViewAsync(
        IDbConnection db,
        DmReleasedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    /// <inheritdoc/>
    public virtual async Task RestoreProviderElementsAsync(
        IDbConnection db,
        IEnumerable<DmProviderElementChange> released,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(released);
        foreach (var sql in released.SelectMany(r => r.RestoreStatements))
        {
            await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates the scope of one migration run: its transaction, its lock and its connection settings.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The scope, which has not begun yet.</returns>
    public virtual DatabaseMigrationScope CreateMigrationScope(IDbConnection db) => new(db);

    /// <summary>
    /// Runs a query outside a transaction without waiting for locks that other connections hold.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="read">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The query's result, or null when a lock stopped it.</returns>
    public virtual Task<TResult?> ReadWithoutWaitingAsync<TResult>(
        IDbConnection db,
        Func<Task<TResult?>> read,
        CancellationToken cancellationToken = default
    )
        where TResult : class => read();

    /// <summary>
    /// Tries a schema change, and returns the database's reason if it refuses the change.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="change">The change.</param>
    /// <param name="tx">The database transaction, which can still be used after a refusal.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Null when the change was made, otherwise the database's reason for refusing it.</returns>
    /// <remarks>
    /// A failed statement can leave a transaction unusable, so inside a transaction the change runs under a savepoint and
    /// is rolled back to it on refusal. For a provider without a known savepoint statement the error is not caught inside
    /// a transaction, because the transaction may not survive it.
    /// </remarks>
    public virtual async Task<string?> TryChangeAsync(
        IDbConnection db,
        Func<Task> change,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var savepoint = tx is null ? null : NewSavepoint();
        var canRecover = tx is null || savepoint is not null || SurvivesRefusalWithoutSavepoint;

        async Task RunAsync(string? sql)
        {
            if (sql is not null)
            {
                await db.ExecuteAsync(new CommandDefinition(sql, transaction: tx, cancellationToken: cancellationToken))
                    .ConfigureAwait(false);
            }
        }

        await RunAsync(savepoint?.Save).ConfigureAwait(false);

        try
        {
            await change().ConfigureAwait(false);
        }
        catch (Exception ex) when (canRecover && IsRefusal(ex) && !DmDatabaseErrors.IsDeadlock(ex))
        {
            // A deadlock is not the database refusing the change: it propagates, for the transaction to be run again.
            // Nor can the caller carry on in a transaction that the database has ended, so that error propagates too.
            if (tx is not null && !await IsTransactionOpenAsync(db, tx, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            await RunAsync(savepoint?.Rollback).ConfigureAwait(false);
            return ex.Message.Split('\n')[0].Trim();
        }

        await RunAsync(savepoint?.Release).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Gets the changes to a table that the database is known to refuse.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table as it exists in the database.</param>
    /// <param name="release">The models whose elements step aside for a change, or null when none do.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The refusals.</returns>
    public virtual Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(DmChangeRefusals.None);

    /// <summary>
    /// Determines whether the database renames an element of this kind in place, without rebuilding the table or
    /// replacing the element.
    /// </summary>
    /// <param name="elementType">The kind of element.</param>
    /// <returns><c>true</c> if the database renames it in place; otherwise, <c>false</c>.</returns>
    public virtual bool CanRenameInPlace(DmSchemaElementType elementType) => false;

    /// <summary>
    /// Gets how the database writes a length in a column type.
    /// </summary>
    /// <param name="sqlType">The column type, such as <c>varchar(50)</c>.</param>
    /// <param name="length">The new length.</param>
    /// <returns>The text to put between the parentheses.</returns>
    public virtual string GetLengthArgument(string sqlType, int length) => length.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public virtual Task<bool> CreatePrimaryKeyOfModelAsync(
        IDbConnection db,
        DmPrimaryKeyConstraint primaryKey,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreatePrimaryKeyConstraintIfNotExistsAsync(db, primaryKey, tx, cancellationToken);

    /// <inheritdoc/>
    public virtual Task<bool> CreateColumnOfModelAsync(
        IDbConnection db,
        DmColumn column,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateColumnIfNotExistsAsync(db, column, tx, cancellationToken);

    /// <inheritdoc/>
    public virtual Task<bool> DropOnlyTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken);

    /// <inheritdoc/>
    public virtual Task<bool> DropOnlyIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropIndexIfExistsAsync(db, schemaName, tableName, indexName, tx, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<List<DmTable>> GetReferencingTablesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var tables = await GetTablesAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false);
        return
        [
            .. tables.Where(t =>
                t.ForeignKeyConstraints.Any(fk =>
                    fk.ReferencedSchemaName is null
                    && NormalizeName(fk.ReferencedTableName).Equals(NormalizeName(tableName), StringComparison.OrdinalIgnoreCase)
                )
            ),
        ];
    }

    /// <inheritdoc/>
    public virtual Task<DmProviderElementPlan> GetProviderElementPlanAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(IgnoreProviderElements(table));

    /// <inheritdoc/>
    public virtual Task ReadProviderElementsAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    /// <inheritdoc/>
    public virtual Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> PrepareProviderElementsAsync(
        IDbConnection db,
        IReadOnlyList<DmTable> tables,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>>([]);

    /// <inheritdoc/>
    public virtual Task<DmProviderElementPlan> ApplyElementsBeforeTableAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(new DmProviderElementPlan());

    /// <inheritdoc/>
    public virtual Task<DmProviderElementPlan> ApplyProviderElementsAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        bool applySharedChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(IgnoreProviderElements(table));

    /// <inheritdoc/>
    public virtual bool NeedsRelease(DmColumnAlteration alteration)
    {
        ArgumentNullException.ThrowIfNull(alteration);
        return alteration.ChangesType;
    }

    /// <inheritdoc/>
    public virtual Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseForRenamesAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    ) => ReleaseTriggersAsync(db, table, existingTableName, columnNames, applyDrops, tx, cancellationToken);

    /// <inheritdoc/>
    public virtual Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseColumnsAsync(
        IDbConnection db,
        DmTable table,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return ReleaseTriggersAsync(db, table, table.TableName, columnNames, applyDrops, tx, cancellationToken);
    }

    /// <summary>
    /// Runs work in the caller's transaction, or in one of its own when the caller has none. Work that fails is undone, where
    /// the database can undo schema changes.
    /// When the connection turns out to be in a transaction that was not passed on, the work runs in that one.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The caller's transaction, or null.</param>
    /// <param name="work">The work, given the transaction, which is null when the caller has one but did not pass it.</param>
    /// <param name="commit">Whether to commit a transaction of its own. Otherwise it is rolled back.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result of the work.</returns>
    public virtual async Task<TResult> InTransactionAsync<TResult>(
        IDbConnection db,
        IDbTransaction? tx,
        Func<IDbTransaction?, Task<TResult>> work,
        bool commit = true,
        CancellationToken cancellationToken = default
    )
    {
        if (tx is not null)
        {
            return await UnderSavepointAsync(db, tx, () => work(tx), cancellationToken).ConfigureAwait(false);
        }

        var opened = db.State != ConnectionState.Open;
        if (opened)
        {
            db.Open();
        }

        try
        {
            IDbTransaction? begun;
            try
            {
                begun = db.BeginTransaction();
            }
            catch (InvalidOperationException)
            {
                // The driver knows of a transaction already: one that was not passed, or a TransactionScope
                begun = null;
            }

            if (begun is null)
            {
                return await work(null).ConfigureAwait(false);
            }

            // Disposing a transaction that is not committed rolls it back
            using var own = begun;
            var result = await work(own).ConfigureAwait(false);
            if (commit)
            {
                own.Commit();
            }

            return result;
        }
        finally
        {
            if (opened)
            {
                db.Close();
            }
        }
    }

    /// <summary>
    /// Gets the statements that create a savepoint, roll back to it and release it, or null when the provider has none.
    /// </summary>
    /// <remarks>
    /// Savepoints are issued as SQL rather than through <see cref="DbTransaction"/>, which older drivers such as
    /// System.Data.SqlClient do not implement.
    /// </remarks>
    /// <param name="name">The name of the savepoint.</param>
    /// <returns>The statements, or null.</returns>
    protected virtual (string Save, string Rollback, string? Release)? GetSavepointSql(string name) => null;

    /// <summary>
    /// Runs statements in one transaction.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="statements">The statements.</param>
    /// <param name="tx">The caller's transaction, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected async Task ExecuteTogetherAsync(
        IDbConnection db,
        IReadOnlyList<string> statements,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        async Task<bool> RunAsync(IDbTransaction? transaction)
        {
            foreach (var sql in statements)
            {
                await ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return true;
        }

        await (statements.Count > 1 ? InTransactionAsync(db, tx, RunAsync, cancellationToken: cancellationToken) : RunAsync(tx)).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the error for a table that does not exist.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The error.</returns>
    protected InvalidOperationException TableNotFound(string? schemaName, string tableName) =>
        new($"Table {GetSchemaQualifiedIdentifierName(schemaName, tableName)} does not exist.");

    /// <summary>
    /// Determines whether a model has elements for this database.
    /// </summary>
    /// <param name="table">The model.</param>
    /// <returns><c>true</c> if it has any; otherwise, <c>false</c>.</returns>
    protected bool HasOwnElements(DmTable table) => table.ProviderElements.Any(e => e.ProviderType == ProviderType);

    /// <summary>
    /// Reads the tables with the given names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="names">The schema and the name of each table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The tables.</returns>
    protected async Task<List<DmTable>> GetTablesByNameAsync(
        IDbConnection db,
        IEnumerable<(string schema_name, string table_name)> names,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var tables = new List<DmTable>();
        foreach (var (schema, name) in names)
        {
            if (await GetTableAsync(db, schema, name, tx, cancellationToken).ConfigureAwait(false) is { } table)
            {
                tables.Add(table);
            }
        }

        return tables;
    }

    /// <summary>
    /// Returns a plan that does nothing except list the elements of the model that are for other databases.
    /// </summary>
    /// <param name="table">The model.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="NotSupportedException">The model has elements for this database, but the provider does not handle them.</exception>
    protected DmProviderElementPlan IgnoreProviderElements(DmTable table)
    {
        if (table.ProviderElements.FirstOrDefault(e => e.ProviderType == ProviderType) is { } element)
        {
            throw new NotSupportedException($"Table '{table.TableName}' has {element}, which the {ProviderType} provider does not support.");
        }

        return new DmProviderElementPlan { Ignored = [.. table.ProviderElements] };
    }

    /// <summary>
    /// Determines whether an error means that a change was refused, rather than that something went wrong.
    /// </summary>
    /// <param name="exception">The error.</param>
    /// <returns><c>true</c> if the change was refused; otherwise, <c>false</c>.</returns>
    protected virtual bool IsRefusal(Exception exception) => exception is DbException;

    /// <summary>
    /// Determines whether a transaction can still be committed after a statement failed in it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the transaction is still open; otherwise, <c>false</c>.</returns>
    protected virtual Task<bool> IsTransactionOpenAsync(
        IDbConnection db,
        IDbTransaction tx,
        CancellationToken cancellationToken
    ) => Task.FromResult(true);

    /// <summary>
    /// Gets the SQL of a savepoint with a new name. A database goes back to the last savepoint of a name, and one can have others
    /// inside it, so each needs its own name.
    /// </summary>
    /// <returns>The statements, or <c>null</c> when the database does not need savepoints.</returns>
    private protected (string Save, string Rollback, string? Release)? NewSavepoint() => GetSavepointSql($"dm_{Guid.NewGuid().ToString("N")[..24]}");

    /// <summary>
    /// Runs work in a transaction of the caller, and undoes it when it fails. SQL Server keeps the transaction open then, so a
    /// caller that commits would otherwise keep half of the work, such as a table that lost its policy.
    /// </summary>
    private async Task<TResult> UnderSavepointAsync<TResult>(
        IDbConnection db,
        IDbTransaction tx,
        Func<Task<TResult>> work,
        CancellationToken cancellationToken
    )
    {
        if (NewSavepoint() is not { } savepoint)
        {
            return await work().ConfigureAwait(false);
        }

        await ExecuteAsync(db, savepoint.Save, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        TResult result;
        try
        {
            result = await work().ConfigureAwait(false);
        }
        catch
        {
            try
            {
                await ExecuteAsync(db, savepoint.Rollback, tx: tx, cancellationToken: CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // The database has ended the transaction, so there is nothing left to undo. The first error says why.
            }

            throw;
        }

        if (savepoint.Release is not null)
        {
            await ExecuteAsync(db, savepoint.Release, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return result;
    }
}
