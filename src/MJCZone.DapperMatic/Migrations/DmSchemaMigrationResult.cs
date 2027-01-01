namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What <see cref="DmMigrator.MigrateSchemasAsync"/> did, schema by schema.
/// </summary>
public sealed class DmSchemaMigrationResult
{
    /// <summary>Gets each schema's outcome: the shared schema's first, then the others in the order listed.</summary>
    public required IReadOnlyList<DmSchemaMigrationOutcome> Schemas { get; init; }

    /// <summary>Gets a value indicating whether every schema was migrated.</summary>
    public bool Succeeded => Schemas.All(s => s.Exception is null);

    /// <summary>Gets the schemas that failed, which a later run migrates again: nothing of theirs was recorded.</summary>
    public IEnumerable<DmSchemaMigrationOutcome> Failed => Schemas.Where(s => s.Exception is not null);
}
