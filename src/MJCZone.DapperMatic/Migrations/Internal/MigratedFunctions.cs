using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// The functions with one name that are registered with a migrator. PostgreSQL can have several, with different parameters.
/// </summary>
internal sealed class MigratedFunctions : MigratedObject
{
    private readonly List<DmProviderFunction> _functions;

    /// <summary>
    /// Initializes a new instance of the <see cref="MigratedFunctions"/> class.
    /// </summary>
    /// <param name="functions">The functions, which have one schema, name and kind of database.</param>
    /// <param name="modelType">The class that describes the first one, or null.</param>
    public MigratedFunctions(IEnumerable<DmProviderFunction> functions, Type? modelType)
    {
        _functions = [.. functions];
        ModelType = modelType;
    }

    /// <inheritdoc/>
    public override string Kind => "function";

    /// <inheritdoc/>
    public override string? SchemaName => _functions[0].SchemaName;

    /// <inheritdoc/>
    public override string Name => _functions[0].FunctionName;

    /// <inheritdoc/>
    public override bool ComesBeforeTables => true;

    /// <inheritdoc/>
    public override bool IsFor(DbProviderType providerType) => _functions[0].ProviderType == providerType;

    /// <summary>
    /// Adds another function with the same name.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <returns>False when the database could not tell it apart from one that is registered already.</returns>
    public bool TryAdd(DmProviderFunction function)
    {
        if (!function.CanShareName || _functions.Exists(f => f.Parameters == function.Parameters))
        {
            return false;
        }

        _functions.Add(function);
        return true;
    }

    /// <summary>
    /// Determines whether a function in the database is one of these.
    /// </summary>
    /// <param name="methods">The provider.</param>
    /// <param name="db">The database connection.</param>
    /// <param name="functionName">The name, which can have the types of the parameters.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists and is one of these; otherwise, <c>false</c>.</returns>
    public async Task<bool> HasAsync(
        IDatabaseMethods methods,
        IDbConnection db,
        string functionName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var stored = await methods.GetFunctionAsync(db, SchemaName, functionName, tx, cancellationToken).ConfigureAwait(false);
        foreach (var function in stored is null ? [] : _functions)
        {
            var own = await methods.GetFunctionAsync(db, function, tx, cancellationToken).ConfigureAwait(false);
            if (own is not null && own.Parameters == stored!.Parameters)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public override MigratedObject InSchema(string schemaName) =>
        new MigratedFunctions(_functions.Select(f => f.WithName(schemaName, f.FunctionName)), ModelType);

    /// <inheritdoc/>
    public override async Task<DmObjectMigrationOutcome> ApplyAsync(
        IDatabaseMethods methods,
        IDbConnection db,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var outcome = DmObjectMigrationOutcome.Created;
        foreach (var function in _functions)
        {
            if (!await methods.CreateFunctionIfNotExistsAsync(db, function, tx, cancellationToken).ConfigureAwait(false))
            {
                await methods.AlterFunctionIfExistsAsync(db, function, tx, cancellationToken).ConfigureAwait(false);
                outcome = DmObjectMigrationOutcome.Updated;
            }
        }

        return outcome;
    }

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, string?>> GetFacets(DbProviderType providerType) =>
        _functions.SelectMany(f => f.GetFacets());
}
