using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesFunctionExistAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await GetFunctionAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmProviderFunction?> GetFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        return (
            await GetFunctionsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false)
        ).Find(f => IsNameOf(f, functionName));
    }

    /// <inheritdoc/>
    public virtual Task<DmProviderFunction?> GetFunctionAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireOwnFunction(function);
        return FindFunctionAsync(db, function, tx, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<List<DmProviderFunction>> GetFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<List<DmProviderFunction>>([]);

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetFunctionNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetFunctionsAsync(db, schemaName, functionNameFilter, tx, cancellationToken).ConfigureAwait(false)
            )
                .Select(f => f.FunctionName)
                .Distinct(),
        ];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateFunctionIfNotExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireOwnFunction(function);
        if (await FindFunctionAsync(db, function, tx, cancellationToken).ConfigureAwait(false) is not null)
        {
            return false;
        }

        await ExecuteAsync(db, SqlCreateFunction(function), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AlterFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireOwnFunction(function);
        if (await FindFunctionAsync(db, function, tx, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return false;
        }

        RequireChangeable(stored);
        await ChangeFunctionAsync(db, stored, function, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newFunctionName);
        RequireSupportedName("function", newFunctionName);
        if (
            await GetFunctionAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await RenameStoredFunctionAsync(db, stored, newFunctionName, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newFunctionName);
        RequireSupportedName("function", newFunctionName);
        if (await GetFunctionAsync(db, function, tx, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return false;
        }

        await RenameStoredFunctionAsync(db, stored, newFunctionName, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetFunctionAsync(db, schemaName, functionName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropFunction(stored), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropFunctionIfExistsAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (await GetFunctionAsync(db, function, tx, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropFunction(stored), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Renames a stored function.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="stored">The function as it exists in the database.</param>
    /// <param name="newFunctionName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task RenameStoredFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        string newFunctionName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => ExecuteTogetherAsync(db, SqlRenameFunction(stored, newFunctionName), tx, cancellationToken);

    /// <summary>
    /// Finds the function in the database that a model describes.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The model.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function as it exists in the database, or null.</returns>
    protected virtual Task<DmProviderFunction?> FindFunctionAsync(
        IDbConnection db,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        return GetFunctionAsync(db, function.SchemaName, function.FunctionName, tx, cancellationToken);
    }

    /// <summary>
    /// Changes a function. When the database refuses the new one, the old one stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="stored">The function as it exists in the database.</param>
    /// <param name="function">The function as it must become.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task ChangeFunctionAsync(
        IDbConnection db,
        DmProviderFunction stored,
        DmProviderFunction function,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => ExecuteTogetherAsync(db, [SqlDropFunction(stored), SqlCreateFunction(function)], tx, cancellationToken);

    /// <summary>
    /// Tells whether a function has a name, whatever its case.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="functionName">The name.</param>
    /// <returns><c>true</c> if it has the name.</returns>
    protected bool IsNameOf(DmProviderFunction function, string functionName)
    {
        ArgumentNullException.ThrowIfNull(function);
        return function.FunctionName.Equals(functionName, StringComparison.OrdinalIgnoreCase)
            || function.FunctionName.Equals(NormalizeName(functionName), StringComparison.OrdinalIgnoreCase);
    }

    private static void RequireChangeable(DmProviderFunction stored)
    {
        if (stored.OtherFeatures is { } features)
        {
            throw new ChangeRefusedException(
                $"Function '{stored.FunctionName}' cannot be changed, because that would lose {features}."
            );
        }
    }

    private void RequireOwnFunction(DmProviderFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        if (function.ProviderType != ProviderType)
        {
            throw new ArgumentException(
                $"Function '{function.FunctionName}' is for {function.ProviderType}, not for {ProviderType}.",
                nameof(function)
            );
        }

        if (function.Body is null)
        {
            throw new ArgumentException($"Function '{function.FunctionName}' has no body.", nameof(function));
        }

        RequireSupportedName("schema", function.SchemaName);
        RequireSupportedName("function", function.FunctionName);
    }
}
