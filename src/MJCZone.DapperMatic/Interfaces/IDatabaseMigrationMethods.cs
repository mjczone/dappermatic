using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines what reconciliation and the migrator need to know about a database.
/// </summary>
public interface IDatabaseMigrationMethods
{
    /// <summary>
    /// Gets a value indicating whether the database refuses to change a column that a view uses.
    /// </summary>
    bool RefusesChangesUnderViews { get; }

    /// <summary>
    /// Gets a value indicating whether a transaction can undo changes to tables, triggers and other parts of the schema.
    /// </summary>
    bool HasTransactionalSchemaChanges { get; }

    /// <summary>
    /// Creates the scope of one migration run: its transaction, its lock and its connection settings.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>The scope, which has not begun yet.</returns>
    DatabaseMigrationScope CreateMigrationScope(IDbConnection db);

    /// <summary>
    /// Runs a query outside a transaction without waiting for locks that other connections hold.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="read">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The query's result, or null when a lock stopped it.</returns>
    Task<TResult?> ReadWithoutWaitingAsync<TResult>(
        IDbConnection db,
        Func<Task<TResult?>> read,
        CancellationToken cancellationToken = default
    )
        where TResult : class;

    /// <summary>
    /// Tries a schema change, and returns the database's reason if it refuses the change.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="change">The change.</param>
    /// <param name="tx">The database transaction, which can still be used after a refusal.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Null when the change was made, otherwise the database's reason for refusing it.</returns>
    /// <remarks>
    /// The error is thrown instead when it is a deadlock, or when the transaction did not survive it.
    /// </remarks>
    Task<string?> TryChangeAsync(
        IDbConnection db,
        Func<Task> change,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Runs work in the caller's transaction, or in one of its own when the caller has none. Work that fails is undone, where
    /// the database can undo schema changes.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The caller's transaction, or null.</param>
    /// <param name="work">The work, given the transaction, which is null when the caller has one but did not pass it.</param>
    /// <param name="commit">Whether to commit a transaction of its own. Otherwise it is rolled back.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result of the work.</returns>
    Task<TResult> InTransactionAsync<TResult>(
        IDbConnection db,
        IDbTransaction? tx,
        Func<IDbTransaction?, Task<TResult>> work,
        bool commit = true,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a column of a model, with the keys of the model that the database wants together with the column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column, without the constraints that are created separately.</param>
    /// <param name="model">The model.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, false if it existed.</returns>
    Task<bool> CreateColumnOfModelAsync(
        IDbConnection db,
        DmColumn column,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates the primary key of a model, in the form that the rest of the model needs.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="primaryKey">The primary key.</param>
    /// <param name="model">The model.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key was created, false if the table had one.</returns>
    Task<bool> CreatePrimaryKeyOfModelAsync(
        IDbConnection db,
        DmPrimaryKeyConstraint primaryKey,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the changes to a table that the database is known to refuse.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table as it exists in the database.</param>
    /// <param name="release">The models whose elements step aside for a change, or null when none do.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The refusals.</returns>
    Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Throws when DapperMatic cannot create something with a name, because the name has characters that it would remove.
    /// </summary>
    /// <param name="kind">What the name is for, such as <c>column</c>.</param>
    /// <param name="name">The name. Nothing is checked when it is null.</param>
    /// <param name="tableName">The table that the element is on, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the name has such a character.</exception>
    void RequireSupportedName(string kind, string? name, string? tableName = null);

    /// <summary>
    /// Throws when DapperMatic cannot create a table, or something on it, because of characters in a name.
    /// </summary>
    /// <param name="table">The table, with the columns, constraints and indexes to create.</param>
    /// <exception cref="ArgumentException">Thrown when a name has such a character.</exception>
    void RequireSupportedNames(DmTable table);

    /// <summary>
    /// Determines whether the database renames an element of this kind in place, without rebuilding the table or
    /// replacing the element.
    /// </summary>
    /// <param name="elementType">The kind of element.</param>
    /// <returns><c>true</c> if the database renames it in place; otherwise, <c>false</c>.</returns>
    bool CanRenameInPlace(DmSchemaElementType elementType);

    /// <summary>
    /// Gets how the database writes a length in a column type.
    /// </summary>
    /// <param name="sqlType">The column type, such as <c>varchar(50)</c>.</param>
    /// <param name="length">The new length.</param>
    /// <returns>The text to put between the parentheses.</returns>
    string GetLengthArgument(string sqlType, int length);

    /// <summary>
    /// Drops a table, but none of the objects outside it that depend on it, such as views. The database refuses to drop a
    /// table that it would not leave them working without.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the table was dropped; <c>false</c> if it does not exist.</returns>
    Task<bool> DropOnlyTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops an index, but none of the objects that depend on it, such as a foreign key that references its columns.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the index was dropped; <c>false</c> if it does not exist.</returns>
    Task<bool> DropOnlyIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the tables that have a foreign key to a table, in whatever schema they are.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the referenced table.</param>
    /// <param name="tableName">The name of the referenced table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The tables. The referenced table is one of them when it references itself.</returns>
    Task<List<DmTable>> GetReferencingTablesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Compares what the model has for this database only, such as PostgreSQL policies, with the table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="existingTableName">The name the table has in the database now, which differs from the model's before a rename.</param>
    /// <param name="applyChanges">Whether to plan changes to existing elements that differ. Otherwise they are drift.</param>
    /// <param name="applyDrops">Whether to plan the drops the model declares. Otherwise they are drift.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan.</returns>
    Task<DmProviderElementPlan> GetProviderElementPlanAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Reads what tables have on this database only, such as policies, into <see cref="DmTable.ProviderElements"/>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the tables.</param>
    /// <param name="tables">The tables, as they were read.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// This is separate from <c>GetTablesAsync</c>, because it takes more queries, and most of the methods that read a table do
    /// not need it.
    /// </remarks>
    Task ReadProviderElementsAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates what has to be committed before a migration can use it, such as a new value of a PostgreSQL enum. It uses a
    /// transaction of its own, and only adds things, so it does no harm when the migration then fails.
    /// </summary>
    /// <param name="db">The database connection, without a transaction.</param>
    /// <param name="tables">The models of the tables that the migration will change.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What was created, each with the model that declares it.</returns>
    Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> PrepareProviderElementsAsync(
        IDbConnection db,
        IReadOnlyList<DmTable> tables,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates and changes the provider elements that have to be there before the table is, such as the types of its columns.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="applyChanges">Whether to change those that differ. Missing ones are always created.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The changes. <see cref="ApplyProviderElementsAsync"/> reports the differences that remain.</returns>
    Task<DmProviderElementPlan> ApplyElementsBeforeTableAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Brings what the model has for this database only in line with the model. The table exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="applyChanges">Whether to change existing elements that differ. Otherwise they are drift.</param>
    /// <param name="applySharedChanges">The same for elements that other tables can use too, such as the type of a column.</param>
    /// <param name="applyDrops">Whether to make the drops the model declares. Otherwise they are drift.</param>
    /// <param name="tx">The database transaction. Without one, the changes get a transaction of their own.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The changes that were made.</returns>
    /// <remarks>
    /// A change that the database refuses is an error, unlike a column change: skipping a policy could leave a table open.
    /// </remarks>
    Task<DmProviderElementPlan> ApplyProviderElementsAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        bool applySharedChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether the elements that use a column have to be released before the column is altered.
    /// </summary>
    /// <param name="alteration">The alteration.</param>
    /// <returns><c>true</c> if they do; otherwise, <c>false</c>.</returns>
    bool NeedsRelease(DmColumnAlteration alteration);

    /// <summary>
    /// Drops the elements, such as SQL Server policies, that keep a table or its columns from being renamed. The caller
    /// applies the provider elements of the models afterwards, which creates them again.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model of the table.</param>
    /// <param name="existingTableName">The name the table has now. The table is about to be renamed when it differs from the model's.</param>
    /// <param name="relatedTables">Other models whose elements can use the table.</param>
    /// <param name="columnNames">The names, as they are now, of the columns that are about to be renamed.</param>
    /// <param name="applyDrops">Whether the drops the model declares are made.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The elements that were dropped, each with its model.</returns>
    Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseForRenamesAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops the elements of the model that keep the database from changing or dropping columns. Applying the model's
    /// elements afterwards, in the same transaction, creates them again.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="relatedTables">The models of other tables, whose elements can use the columns too.</param>
    /// <param name="columnNames">The columns, as they are named in the database.</param>
    /// <param name="applyDrops">Whether to also drop the elements that the model declares as dropped. Those stay away.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The dropped elements, each with the model it is in.</returns>
    Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseColumnsAsync(
        IDbConnection db,
        DmTable table,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates something that only this database has and that belongs to no table, if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="providerObject">The object.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateProviderObjectIfNotExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes something that only this database has and that belongs to no table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="providerObject">The object as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists; otherwise, <c>false</c>.</returns>
    Task<bool> UpdateProviderObjectIfExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops something that only this database has and that belongs to no table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="kind">What it is, as in <see cref="DmProviderObject.Kind"/>.</param>
    /// <param name="schemaName">Its schema, or null for the default schema.</param>
    /// <param name="objectName">Its name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropProviderObjectIfExistsAsync(
        IDbConnection db,
        string kind,
        string? schemaName,
        string objectName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops the views that use a table or a view, when the database refuses to change what a view uses. It drops none unless it can
    /// drop them all: a view that is not in <paramref name="views"/>, but uses the table too, would stop the change anyway.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table or view, or null for the default schema.</param>
    /// <param name="relationName">The name of the table or view that is about to change.</param>
    /// <param name="columnNames">The columns that are about to change, as they are named in the database. Views that use only other
    /// columns stay. Null when it is not about columns.</param>
    /// <param name="views">The views that the caller can create again.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The dropped views. None when the database does not need this.</returns>
    Task<IReadOnlyList<DmReleasedView>> ReleaseViewsAsync(
        IDbConnection db,
        string? schemaName,
        string relationName,
        IReadOnlyCollection<string>? columnNames,
        IReadOnlyCollection<(string? SchemaName, string ViewName)> views,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gives elements that stepped aside for a change of a column, and that exist again, what their model does not have.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="released">What <see cref="ReleaseColumnsAsync"/> and <see cref="ReleaseForRenamesAsync"/> dropped.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task RestoreProviderElementsAsync(
        IDbConnection db,
        IEnumerable<DmProviderElementChange> released,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gives a view that <see cref="ReleaseViewsAsync"/> dropped, and that exists again, what its model does not have.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="view">The view, as it was dropped.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>What belongs to a column that the view no longer has, such as an index, does not come back.</remarks>
    Task RestoreViewAsync(
        IDbConnection db,
        DmReleasedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
