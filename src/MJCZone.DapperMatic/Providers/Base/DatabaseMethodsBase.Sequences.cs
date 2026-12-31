using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Gets a value indicating whether a sequence can get another first number while it goes on from the number it has reached.
    /// </summary>
    protected virtual bool CanAlterSequenceStart => false;

    /// <inheritdoc/>
    public virtual Task<bool> SupportsSequencesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    /// <inheritdoc/>
    public virtual async Task<bool> DoesSequenceExistAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await GetSequenceAsync(db, schemaName, sequenceName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmSequence?> GetSequenceAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceName);
        return (
            await GetSequencesAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false)
        ).Find(s => s.SequenceName.Equals(NormalizeName(sequenceName), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmSequence>> GetSequencesAsync(
        IDbConnection db,
        string? schemaName,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await SupportsSequencesAsync(db, tx, cancellationToken).ConfigureAwait(false))
        {
            return [];
        }

        var (sql, parameters) = SqlGetSequences(schemaName, sequenceNameFilter);
        return ToSequences(
            await QueryAsync<SequenceRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false)
        );
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetSequenceNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? sequenceNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetSequencesAsync(db, schemaName, sequenceNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(s => s.SequenceName),
        ];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateSequenceIfNotExistsAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireValidSequence(sequence);
        if (!await SupportsSequencesAsync(db, tx, cancellationToken).ConfigureAwait(false))
        {
            throw new NotSupportedException(
                $"This database has no sequences, so '{sequence.SequenceName}' cannot be created. PostgreSQL, SQL Server and MariaDB have them."
            );
        }

        if (
            await DoesSequenceExistAsync(db, sequence.SchemaName, sequence.SequenceName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteAsync(db, SqlCreateSequence(sequence), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AlterSequenceIfExistsAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireValidSequence(sequence);
        if (
            await GetSequenceAsync(db, sequence.SchemaName, sequence.SequenceName, tx, cancellationToken)
                .ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        if (stored.OtherFeatures is { } features)
        {
            throw new ChangeRefusedException(
                $"Sequence '{stored.SequenceName}' cannot be changed, because that would lose {features}."
            );
        }

        if (IsSameSequence(stored, sequence))
        {
            return true;
        }

        await ExecuteAsync(db, SqlAlterSequence(stored, sequence), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameSequenceIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        string newSequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newSequenceName);
        RequireSupportedName("sequence", newSequenceName);
        if (
            await GetSequenceAsync(db, schemaName, sequenceName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await RequireUnusedSequenceAsync(db, stored, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlRenameSequence(schemaName, stored.SequenceName, newSequenceName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropSequenceIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetSequenceAsync(db, schemaName, sequenceName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await RequireUnusedSequenceAsync(db, stored, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlDropSequence(schemaName, stored.SequenceName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Refuses to rename or drop a sequence that a column uses, where the database would accept it and every insert would
    /// fail afterwards.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="sequence">The sequence as it exists in the database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task RequireUnusedSequenceAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.CompletedTask;

    /// <summary>
    /// Gets the cache size that a sequence has when it is read back.
    /// </summary>
    /// <param name="cacheSize">The size it was created with.</param>
    /// <returns>The size, or null for the size that the database reads as its default.</returns>
    protected virtual int? ReadSequenceCache(int cacheSize) => cacheSize;

    /// <summary>
    /// Gets the lowest and the highest number that a sequence of a type can have in this database.
    /// </summary>
    /// <param name="type">The type of the numbers.</param>
    /// <returns>The limits. For a <see cref="decimal"/>, those of <see cref="long"/>, unless the database has fewer digits.</returns>
    protected virtual (long Lowest, long Highest) GetSequenceLimits(Type type) =>
        type == typeof(byte) ? (byte.MinValue, byte.MaxValue)
        : type == typeof(short) ? (short.MinValue, short.MaxValue)
        : type == typeof(int) ? (int.MinValue, int.MaxValue)
        : (long.MinValue, long.MaxValue);

    /// <summary>
    /// Fills in what a model leaves to the default, so that it means the same in every database.
    /// </summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The numbers.</returns>
    protected (long Start, long Min, long Max) ResolveSequence(DmSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var (lowest, highest) = GetSequenceLimits(sequence.DotnetType);
        var countsDown = sequence.IncrementBy < 0;
        var min = sequence.MinValue ?? (countsDown ? lowest : 1);
        var max = sequence.MaxValue ?? (countsDown ? -1 : highest);
        return (sequence.StartValue ?? (countsDown ? max : min), min, max);
    }

    /// <summary>
    /// Tells whether a sequence is as its model describes it. The start is left out, because it matters only at creation, and
    /// so is a cache size that the model does not state.
    /// </summary>
    /// <param name="stored">The sequence as it exists in the database.</param>
    /// <param name="declared">The model.</param>
    /// <returns><c>true</c> if there is nothing to change.</returns>
    protected virtual bool IsSameSequence(DmSequence stored, DmSequence declared)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(declared);
        var (storedStart, storedMin, storedMax) = ResolveSequence(stored);
        var (start, min, max) = ResolveSequence(declared);
        return stored.IncrementBy == declared.IncrementBy
            && storedMin == min
            && storedMax == max
            && (storedStart == start || !CanAlterSequenceStart)
            && stored.IsCycling == declared.IsCycling
            && (declared.CacheSize is not { } size || stored.CacheSize == ReadSequenceCache(size))
            && (SqlSequenceType(declared.DotnetType) is not { } type || type == SqlSequenceType(stored.DotnetType));
    }

    /// <summary>
    /// Makes models of what the catalog says about sequences. A number that is the default anyway is left out.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The sequences.</returns>
    protected List<DmSequence> ToSequences(IEnumerable<SequenceRow> rows) =>
        [
            .. rows.Select(row =>
            {
                var sequence = new DmSequence(
                    row.schema_name,
                    row.sequence_name,
                    incrementBy: row.increment_by,
                    isCycling: row.is_cycling,
                    cacheSize: row.cache_size,
                    dotnetType: GetSequenceType(row.sql_type)
                )
                {
                    OtherFeatures = row.min_value is null || row.max_value is null || row.start_value is null
                        ? "numbers with more than 64 bits"
                        : null,
                };
                var (_, min, max) = ResolveSequence(sequence);
                sequence.MinValue = row.min_value == min ? null : row.min_value;
                sequence.MaxValue = row.max_value == max ? null : row.max_value;
                var (start, _, _) = ResolveSequence(sequence);
                sequence.StartValue = row.start_value == start ? null : row.start_value;
                return sequence;
            }),
        ];

    private static Type GetSequenceType(string? sqlType) =>
        sqlType?.ToLowerInvariant() switch
        {
            "tinyint" => typeof(byte),
            "smallint" => typeof(short),
            "int" or "integer" => typeof(int),
            "decimal" or "numeric" => typeof(decimal),
            _ => typeof(long),
        };

    private void RequireValidSequence(DmSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        RequireSupportedName("schema", sequence.SchemaName);
        RequireSupportedName("sequence", sequence.SequenceName);
        if (sequence.IncrementBy == 0)
        {
            throw new ArgumentException($"The step of sequence '{sequence.SequenceName}' cannot be 0.", nameof(sequence));
        }

        var (start, min, max) = ResolveSequence(sequence);
        if (min >= max || start < min || start > max)
        {
            throw new ArgumentException(
                $"Sequence '{sequence.SequenceName}' starts at {start}, which must be between its lowest number {min} and its"
                    + $" highest number {max}.",
                nameof(sequence)
            );
        }
    }

    /// <summary>
    /// What the catalog says about a sequence.
    /// </summary>
    protected sealed class SequenceRow
    {
#pragma warning disable SA1300, SA1600, IDE1006, CS1591 // The names are those of the columns
        public string? schema_name { get; set; }

        public string sequence_name { get; set; } = string.Empty;

        public string? sql_type { get; set; }

        public long? start_value { get; set; }

        public long increment_by { get; set; }

        public long? min_value { get; set; }

        public long? max_value { get; set; }

        public int? cache_size { get; set; }

        public bool is_cycling { get; set; }
#pragma warning restore SA1300, SA1600, IDE1006, CS1591
    }
}
