using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// Something that only one database has, such as a materialized view, that is registered with a migrator.
/// </summary>
internal sealed class MigratedProviderObject : MigratedObject
{
    private readonly DmProviderObject _object;

    /// <summary>
    /// Initializes a new instance of the <see cref="MigratedProviderObject"/> class.
    /// </summary>
    /// <param name="providerObject">The model.</param>
    /// <param name="modelType">The class that describes it, or null.</param>
    public MigratedProviderObject(DmProviderObject providerObject, Type? modelType)
    {
        _object = providerObject;
        ModelType = modelType;
    }

    /// <inheritdoc/>
    public override string Kind => _object.Kind;

    /// <inheritdoc/>
    public override string? SchemaName => _object.SchemaName;

    /// <inheritdoc/>
    public override string Name => _object.Name;

    /// <inheritdoc/>
    public override bool CanStepAside => true;

    /// <inheritdoc/>
    public override bool IsFor(DbProviderType providerType) => _object.ProviderType == providerType;

    /// <inheritdoc/>
    public override MigratedObject InSchema(string schemaName) =>
        new MigratedProviderObject(_object.InSchema(schemaName), ModelType);

    /// <inheritdoc/>
    public override async Task<DmObjectMigrationOutcome> ApplyAsync(
        IDatabaseMethods methods,
        IDbConnection db,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (await methods.CreateProviderObjectIfNotExistsAsync(db, _object, tx, cancellationToken).ConfigureAwait(false))
        {
            return DmObjectMigrationOutcome.Created;
        }

        await methods.UpdateProviderObjectIfExistsAsync(db, _object, tx, cancellationToken).ConfigureAwait(false);
        return DmObjectMigrationOutcome.Updated;
    }

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, string?>> GetFacets(DbProviderType providerType) =>
        _object.GetFacets();
}
