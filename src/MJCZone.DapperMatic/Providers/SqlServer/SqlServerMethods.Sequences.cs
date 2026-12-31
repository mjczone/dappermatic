using System.Data;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public override Task<bool> SupportsSequencesAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(true);

    /// <inheritdoc/>
    /// <remarks>A decimal sequence is created with 18 digits, SQL Server's default.</remarks>
    protected override (long Lowest, long Highest) GetSequenceLimits(Type type) =>
        type == typeof(decimal) ? (-999_999_999_999_999_999, 999_999_999_999_999_999) : base.GetSequenceLimits(type);
}
