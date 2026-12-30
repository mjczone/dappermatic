using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    protected internal override string? DescribeAutoIncrementRefusal(DmTable table, DmColumn column) =>
        HasOtherAutoIncrement(table, column) ? "SQL Server allows only one in a table" : null;

    /// <summary>
    /// Checks SQL Server-specific metadata for auto-increment indicators.
    /// </summary>
    /// <param name="metadata">Provider-specific metadata object.</param>
    /// <returns>True if the metadata indicates auto-increment, false otherwise.</returns>
    protected override bool CheckProviderSpecificAutoIncrement(object metadata)
    {
        // SQL Server uses is_identity flag
        return metadata switch
        {
            bool isIdentity => isIdentity,
            int isIdentity => isIdentity == 1,
            _ => false,
        };
    }
}
