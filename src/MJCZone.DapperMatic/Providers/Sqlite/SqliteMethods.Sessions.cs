namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    protected override string SqlSetSessionValue(string name) =>
        throw new NotSupportedException($"{ProviderType} has no session values: SQLite has no sessions to keep them in.");
}
