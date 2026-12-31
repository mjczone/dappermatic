using System.Data;
using System.Globalization;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// A sequence that is registered with a migrator.
/// </summary>
internal sealed class MigratedSequence : MigratedObject
{
    private readonly DmSequence _sequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="MigratedSequence"/> class.
    /// </summary>
    /// <param name="sequence">The model.</param>
    /// <param name="modelType">The class that describes it, or null.</param>
    public MigratedSequence(DmSequence sequence, Type? modelType)
    {
        _sequence = sequence;
        ModelType = modelType;
    }

    /// <inheritdoc/>
    public override string Kind => "sequence";

    /// <inheritdoc/>
    public override string? SchemaName => _sequence.SchemaName;

    /// <inheritdoc/>
    public override string Name => _sequence.SequenceName;

    /// <inheritdoc/>
    public override IReadOnlyList<string> PreviousNames => [.. _sequence.PreviousNames];

    /// <inheritdoc/>
    public override bool ComesBeforeTables => true;

    /// <inheritdoc/>
    public override MigratedObject InSchema(string schemaName) =>
        new MigratedSequence(
            new DmSequence(
                schemaName,
                _sequence.SequenceName,
                _sequence.StartValue,
                _sequence.IncrementBy,
                _sequence.MinValue,
                _sequence.MaxValue,
                _sequence.IsCycling,
                _sequence.CacheSize,
                _sequence.DotnetType,
                _sequence.PreviousNames
            ),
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
        if (!await methods.SupportsSequencesAsync(db, tx, cancellationToken).ConfigureAwait(false))
        {
            return DmObjectMigrationOutcome.NotSupported;
        }

        if (!await methods.DoesSequenceExistAsync(db, SchemaName, Name, tx, cancellationToken).ConfigureAwait(false))
        {
            foreach (var previousName in _sequence.PreviousNames)
            {
                if (
                    await methods
                        .RenameSequenceIfExistsAsync(db, SchemaName, previousName, Name, tx, cancellationToken)
                        .ConfigureAwait(false)
                )
                {
                    break;
                }
            }
        }

        if (await methods.CreateSequenceIfNotExistsAsync(db, _sequence, tx, cancellationToken).ConfigureAwait(false))
        {
            return DmObjectMigrationOutcome.Created;
        }

        await methods.AlterSequenceIfExistsAsync(db, _sequence, tx, cancellationToken).ConfigureAwait(false);
        return DmObjectMigrationOutcome.Updated;
    }

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, string?>> GetFacets(DbProviderType providerType) =>
        [
            new("type", _sequence.DotnetType.ToString()),
            new("start", Text(_sequence.StartValue)),
            new("increment", Text(_sequence.IncrementBy)),
            new("min", Text(_sequence.MinValue)),
            new("max", Text(_sequence.MaxValue)),
            new("cycling", _sequence.IsCycling ? "1" : "0"),
            new("cache", Text(_sequence.CacheSize)),
            .. _sequence.PreviousNames.Select(n => new KeyValuePair<string, string?>("previous", n)),
        ];

    private static string? Text(long? value) => value?.ToString(CultureInfo.InvariantCulture);
}
