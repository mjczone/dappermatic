namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    /// <remarks>MySQL and MariaDB call every primary key <c>PRIMARY</c>.</remarks>
    public override bool SupportsPrimaryKeyNames => false;
}
