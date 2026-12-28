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
    /// Gets the changes to a table that the database is known to refuse.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table as it exists in the database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The refusals.</returns>
    Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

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
}
