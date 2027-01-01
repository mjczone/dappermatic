namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// One schema's part of a <see cref="DmMigrator.MigrateSchemasAsync"/> run.
/// </summary>
public sealed class DmSchemaMigrationOutcome
{
    /// <summary>Gets the schema; null for the provider's default, where the shared models are when no shared schema is set.</summary>
    public required string? SchemaName { get; init; }

    /// <summary>Gets a value indicating whether the schema holds the shared models.</summary>
    public bool IsShared { get; init; }

    /// <summary>Gets what the schema's run did, or null if it failed.</summary>
    public DmMigrationResult? Result { get; init; }

    /// <summary>Gets why the schema's run failed, or null if it did not.</summary>
    public Exception? Exception { get; init; }
}
