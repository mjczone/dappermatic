using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines the methods for functions. Applications use them through <c>db.PostgreSql()</c>, <c>db.SqlServer()</c> and
/// <c>db.MySql()</c>, which take the functions of that database. SQLite has no functions of its own.
/// </summary>
public interface IDatabaseFunctionMethods
{
    /// <summary>
    /// Checks whether a function exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesFunctionExistAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a function.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    Task<DmProviderFunction?> GetFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the functions of a schema.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    Task<List<DmProviderFunction>> GetFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the functions of a schema.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetFunctionNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateFunctionIfNotExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes a function to match its model, if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The function as it must become.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a function if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="newFunctionName">The new name, without parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a function if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the stored function that a declared one stands for: one of the same name and, where functions can share a name, the same
    /// parameters.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The declared function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    Task<DmProviderFunction?> GetFunctionAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames the stored function that a declared one stands for, if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The declared function.</param>
    /// <param name="newFunctionName">The new name, without parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops the stored function that a declared one stands for, if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The declared function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
