using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    /// <remarks>The key is nonclustered when the model says so, or when an index of the model is clustered.</remarks>
    public override Task<bool> CreatePrimaryKeyOfModelAsync(
        IDbConnection db,
        DmPrimaryKeyConstraint primaryKey,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(primaryKey);
        ArgumentNullException.ThrowIfNull(model);
        return CreatePrimaryKeyAsync(
            db,
            primaryKey.SchemaName,
            primaryKey.TableName,
            primaryKey.ConstraintName,
            [.. primaryKey.Columns],
            SqlPrimaryKey(model),
            tx,
            cancellationToken
        );
    }
}
