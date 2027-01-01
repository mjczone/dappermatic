using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// The methods that <c>db.PostgreSql()</c>, <c>db.SqlServer()</c> and <c>db.MySql()</c> have in common: those for triggers, and those
/// for functions.
/// </summary>
/// <typeparam name="TTrigger">The triggers of the database.</typeparam>
/// <typeparam name="TFunction">The functions of the database.</typeparam>
public abstract class DatabaseConnectionMethodsWithFunctions<TTrigger, TFunction> : DatabaseConnectionMethods<TTrigger>
    where TTrigger : DmProviderTrigger
    where TFunction : DmProviderFunction
{
    private readonly IDbConnection _db;
    private readonly IDatabaseFunctionMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConnectionMethodsWithFunctions{TTrigger, TFunction}"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The methods of the database.</param>
    private protected DatabaseConnectionMethodsWithFunctions(IDbConnection db, IDatabaseMethods methods)
        : base(db, methods)
    {
        _db = db;
        _methods = methods;
    }

    /// <summary>
    /// Checks whether a function exists.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesFunctionExistAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesFunctionExistAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Checks whether a function exists.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public async Task<bool> DoesFunctionExistAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetFunctionAsync(type, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <summary>
    /// Checks whether a function exists.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesFunctionExistAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesFunctionExistAsync(_db, schemaName, functionName, tx, cancellationToken);

    /// <summary>
    /// Gets a function.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    public Task<TFunction?> GetFunctionAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetFunctionAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets a function.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    public async Task<TFunction?> GetFunctionAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await _methods
            .GetFunctionAsync(_db, DmProviderFunctionFactory.GetRequiredFunction<TFunction>(type), tx, cancellationToken)
            .ConfigureAwait(false)
        as TFunction;

    /// <summary>
    /// Gets a function.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    public async Task<TFunction?> GetFunctionAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await _methods.GetFunctionAsync(_db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false)
        as TFunction;

    /// <summary>
    /// Gets the functions of a schema.
    /// </summary>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    public async Task<List<TFunction>> GetFunctionsAsync(
        string? schemaName = null,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await _methods
                    .GetFunctionsAsync(_db, schemaName, functionNameFilter, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Cast<TFunction>(),
        ];

    /// <summary>
    /// Gets the names of the functions of a schema.
    /// </summary>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetFunctionNamesAsync(
        string? schemaName = null,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetFunctionNamesAsync(_db, schemaName, functionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateFunctionIfNotExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateFunctionIfNotExistsAsync(DmProviderFunctionFactory.GetRequiredFunction<TFunction>(type), tx, cancellationToken);

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync(
        TFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateFunctionIfNotExistsAsync(_db, function, tx, cancellationToken);

    /// <summary>
    /// Changes a function to match its model, if it exists. When the database refuses the new one, the old one stays.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFunctionIfExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterFunctionIfExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Changes a function to match its model, if it exists. When the database refuses the new one, the old one stays.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFunctionIfExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterFunctionIfExistsAsync(DmProviderFunctionFactory.GetRequiredFunction<TFunction>(type), tx, cancellationToken);

    /// <summary>
    /// Changes a function to match its model, if it exists. When the database refuses the new one, the old one stays.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFunctionIfExistsAsync(
        TFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterFunctionIfExistsAsync(_db, function, tx, cancellationToken);

    /// <summary>
    /// Renames a function if it exists.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="newFunctionName">The new name, without parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFunctionIfExistsAsync<T>(
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RenameFunctionIfExistsAsync(typeof(T), newFunctionName, tx, cancellationToken);

    /// <summary>
    /// Renames a function if it exists.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="newFunctionName">The new name, without parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFunctionIfExistsAsync(
        Type type,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.RenameFunctionIfExistsAsync(
            _db,
            DmProviderFunctionFactory.GetRequiredFunction<TFunction>(type),
            newFunctionName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Renames a function if it exists.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="newFunctionName">The new name, without parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFunctionIfExistsAsync(
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameFunctionIfExistsAsync(_db, schemaName, functionName, newFunctionName, tx, cancellationToken);

    /// <summary>
    /// Drops a function if it exists. The database refuses it while something it checks uses the function.
    /// </summary>
    /// <typeparam name="T">A class with an attribute for a function of this database.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFunctionIfExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropFunctionIfExistsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Drops a function if it exists. The database refuses it while something it checks uses the function.
    /// </summary>
    /// <param name="type">A class with an attribute for a function of this database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFunctionIfExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.DropFunctionIfExistsAsync(
            _db,
            DmProviderFunctionFactory.GetRequiredFunction<TFunction>(type),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops a function if it exists. The database refuses it while something it checks uses the function.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">
    /// The name of the function. PostgreSQL can have several with one name. Add the types of the parameters to choose one, as in
    /// <c>full_name(text, text)</c>.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFunctionIfExistsAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropFunctionIfExistsAsync(_db, schemaName, functionName, tx, cancellationToken);
}
