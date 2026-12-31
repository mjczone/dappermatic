using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    protected override bool CanAlterSequenceStart => true;

    /// <inheritdoc/>
    public override Task<bool> SupportsSequencesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(true);

    /// <inheritdoc/>
    /// <remarks>
    /// This also finds a sequence that belongs to a column. <see cref="DatabaseMethodsBase.GetSequencesAsync"/> does not list those,
    /// because most are part of a <c>serial</c> or identity column.
    /// </remarks>
    public override async Task<DmSequence?> GetSequenceAsync(
        IDbConnection db,
        string? schemaName,
        string sequenceName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceName);
        var (sql, parameters) = SqlGetSequences(schemaName, null, includeOwned: true);
        var rows = await QueryAsync<SequenceRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return ToSequences(rows).Find(s => s.SequenceName.Equals(NormalizeName(sequenceName), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    protected override bool IsSameSequence(DmSequence stored, DmSequence declared)
    {
        ArgumentNullException.ThrowIfNull(declared);

        // Without a cache, PostgreSQL has a cache of one number, which is also its default
        return base.IsSameSequence(stored, declared)
            || (stored.CacheSize is null && declared.CacheSize is 0 or 1 && base.IsSameSequence(stored, WithoutCacheSize(declared)));

        static DmSequence WithoutCacheSize(DmSequence sequence) =>
            new(
                sequence.SchemaName,
                sequence.SequenceName,
                sequence.StartValue,
                sequence.IncrementBy,
                sequence.MinValue,
                sequence.MaxValue,
                sequence.IsCycling,
                dotnetType: sequence.DotnetType
            );
    }

    /// <inheritdoc/>
    /// <remarks>One number is PostgreSQL's default, and the least it accepts.</remarks>
    protected override int? ReadSequenceCache(int cacheSize) => cacheSize <= 1 ? null : cacheSize;
}
