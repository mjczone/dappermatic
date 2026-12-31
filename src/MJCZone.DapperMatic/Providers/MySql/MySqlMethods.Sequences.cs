using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    protected override bool CanAlterSequenceStart => true;

    /// <inheritdoc/>
    /// <remarks>MariaDB has sequences, and MySQL does not.</remarks>
    public override async Task<bool> SupportsSequencesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        return server.IsMariaDb && server.Version >= new Version(10, 3);
    }

    /// <inheritdoc/>
    /// <remarks>MariaDB keeps the numbers of a sequence in the sequence itself, so each one is read on its own.</remarks>
    public override async Task<List<DmSequence>> GetSequencesAsync(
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

        var (sql, parameters) = SqlGetSequenceNames(sequenceNameFilter);
        var names = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var rows = new List<SequenceRow>();
        foreach (var name in names)
        {
            rows.AddRange(
                await QueryAsync<SequenceRow>(db, SqlGetSequence(name), tx: tx, cancellationToken: cancellationToken)
                    .ConfigureAwait(false)
            );
        }

        return ToSequences(rows);
    }

    /// <inheritdoc/>
    /// <remarks>MariaDB's default is 1000, and it does not tell whether that was asked for.</remarks>
    protected override int? ReadSequenceCache(int cacheSize) => cacheSize == 1000 ? null : cacheSize;

    /// <inheritdoc/>
    /// <remarks>MariaDB keeps the highest and the lowest 64-bit number for itself.</remarks>
    protected override (long Lowest, long Highest) GetSequenceLimits(Type type)
    {
        var (lowest, highest) = base.GetSequenceLimits(type);
        return (Math.Max(lowest, long.MinValue + 1), Math.Min(highest, long.MaxValue - 1));
    }

    /// <inheritdoc/>
    /// <remarks>MariaDB accepts it, and then every insert into the table fails.</remarks>
    protected override async Task RequireUnusedSequenceAsync(
        IDbConnection db,
        DmSequence sequence,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var (sql, parameters) = SqlGetColumnsWithSequence(sequence.SequenceName);
        var columns = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (columns.FirstOrDefault() is { } column)
        {
            throw new ChangeRefusedException(
                $"Sequence '{sequence.SequenceName}' cannot be renamed or dropped, because the default of column '{column}' uses it."
            );
        }
    }
}
