using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// A view that is registered with a migrator.
/// </summary>
internal sealed class MigratedView : MigratedObject
{
    private readonly DmView _view;

    /// <summary>
    /// Initializes a new instance of the <see cref="MigratedView"/> class.
    /// </summary>
    /// <param name="view">The model.</param>
    /// <param name="modelType">The class that describes it, or null.</param>
    public MigratedView(DmView view, Type? modelType)
    {
        _view = view;
        ModelType = modelType;
    }

    /// <inheritdoc/>
    public override string Kind => "view";

    /// <inheritdoc/>
    public override string? SchemaName => _view.SchemaName;

    /// <inheritdoc/>
    public override string Name => _view.ViewName;

    /// <inheritdoc/>
    public override bool CanStepAside => true;

    /// <inheritdoc/>
    public override MigratedObject InSchema(string schemaName) =>
        new MigratedView(
            _view.DefinitionFunc is { } definitionFunc
                ? new DmView(schemaName, _view.ViewName, definitionFunc)
                : new DmView(schemaName, _view.ViewName, _view.Definition),
            ModelType
        );

    /// <inheritdoc/>
    public override async Task<DmObjectMigrationOutcome> ApplyAsync(
        IDatabaseMethods methods,
        IDbConnection db,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (await methods.CreateViewIfNotExistsAsync(db, _view, tx, cancellationToken).ConfigureAwait(false))
        {
            return DmObjectMigrationOutcome.Created;
        }

        await methods.UpdateViewIfExistsAsync(db, _view, tx, cancellationToken).ConfigureAwait(false);
        return DmObjectMigrationOutcome.Updated;
    }

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, string?>> GetFacets(DbProviderType providerType) =>
        [new("definition", _view.GetDefinition(providerType))];
}
