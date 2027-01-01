using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override bool SupportsSessionValues => true;

    /// <inheritdoc/>
    protected override string SqlSetSessionValue(string name) =>
        SessionValueName().IsMatch(name)
            ? "SELECT set_config(@name, COALESCE(@value, ''), false)"
            : throw new ArgumentException(
                $"'{name}' is not a PostgreSQL custom setting: name it with a prefix, as app.tenant_id.",
                nameof(name)
            );

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)+$")]
    private static partial Regex SessionValueName();
}
