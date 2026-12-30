namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    // The name that the tools of SQL Server use for a description
    private const string CommentProperty = "MS_Description";

    /// <inheritdoc/>
    /// <remarks>An extended property has at most 7,500 bytes.</remarks>
    protected internal override int? GetMaxCommentLength(bool isOfColumn) => 3750;
}
